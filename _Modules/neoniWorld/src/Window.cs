using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
namespace NeoniWorld;

sealed class Canvas:Control {
    internal Action? Repaint;
    public Canvas(){SetStyle(ControlStyles.Opaque|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);}
    protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ClassStyle|=32;return cp;}}
    protected override void OnPaint(PaintEventArgs e)=>Repaint?.Invoke();
}

sealed class Strip:Control {
    readonly List<(RectangleF Rect,Action Run)> hits=[];
    public Action<Strip,Graphics,float>? Draw;
    public float ScaleBy=1;
    public int Hover=-1;
    public Action<float,float>? DragAt;
    public Action? EndDrag;
    public Strip(){DoubleBuffered=true;ResizeRedraw=true;TabStop=false;}
    protected override void OnPaint(PaintEventArgs e){
        hits.Clear();var g=e.Graphics;g.ScaleTransform(ScaleBy,ScaleBy);g.SmoothingMode=SmoothingMode.AntiAlias;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        Draw?.Invoke(this,g,Width/ScaleBy);
    }
    public bool Hit(RectangleF r,Action f){
        hits.Add((r,f));return Hover==hits.Count-1;
    }
    int Index(Point p)=>hits.FindIndex(v=>v.Rect.Contains(p.X/ScaleBy,p.Y/ScaleBy));
    protected override void OnMouseMove(MouseEventArgs e){
        if(e.Button==MouseButtons.Left&&DragAt!=null){DragAt(e.X/ScaleBy,e.Y/ScaleBy);return;}
        int n=Index(e.Location);if(n==Hover)return;
        Hover=n;Cursor=n>=0?Cursors.Hand:Cursors.Default;Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e){Hover=-1;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){
        int i=Index(e.Location);
        if(i>=0&&e.Button==MouseButtons.Left)hits[i].Run();
        if(e.Button==MouseButtons.Left)DragAt?.Invoke(e.X/ScaleBy,e.Y/ScaleBy);
    }
    protected override void OnMouseUp(MouseEventArgs e)=>EndDrag?.Invoke();
}

sealed partial class Window:Form {
    readonly Canvas canvas=new();
    readonly Strip top=new(),bottom=new();
    readonly Studio s=new();
    Camera Cam=>s.Cam;
    Plan Home=>s.Home;
    readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"neoniWorld","Studio");
    readonly Dictionary<Kind,Bitmap> images=[];
    Gpu? gpu;
    readonly List<Vertex> scratch=new(400000);
    Camera? homeCamera;
    bool fins=true,oldDrawer;
    bool previewUse;
    void EndPreview(){
        if(!previewUse)return;
        previewUse=false;Redraw();
    }
    int place;
    Stance stance;
    bool ViewingKora=>Cam.Town&&place==District.KoraView;
    void ToggleTown(){
        EndPreview();
        FinishEdit();
        s.Cancel();
        yard=null;moving=null;
        if(Cam.Town){
            s.Cam=homeCamera!;drawer=oldDrawer;homeCamera=null;
            Text="neoniWorld   /   Home studio";
        }else{
            homeCamera=Cam;oldDrawer=drawer;drawer=false;
            s.Cam=new Camera{Town=true};
            Text="neoniWorld   /   Town";
        }
        Arrange();
        dirty=true;
        if(Cam.Town)FocusPlace(Math.Max(0,place));else Redraw();
    }
    void FocusPlace(int i){
        int old=place;
        dirty|=yard!=null;yard=null;moving=null;
        if(i==1)currentPlot=District.Homes.First(h=>h.Owner=="Neoni");
        FinishEdit();
        if(i==District.CherryView&&!Scene.HasCherry)i=0;
        if(i==District.KoraView&&!KoraRig.Available)i=0;
        place=i;
        Arrange();
        District.Focus(Cam,i,canvas.Width/(float)Math.Max(1,canvas.Height));
        if(EditingFace)PortraitView(0);
        Cam.Set(canvas.Width,canvas.Height);Redraw(old!=i&&
            (old is District.CherryView or District.KoraView||EditingFace||ViewingKora));
    }
    bool dirty=true,drawer=true,drag,newClick,full;
    int group,page,shown,viewBefore;
    Point prev,origin;
    readonly string? testDir;
    bool CloseLights=>s.View==1||s.View==4;
    public Window(string? capture,bool kora=false){
        testDir=capture;
        Text="neoniWorld   /   Home studio";
        AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.CenterScreen;
        KeyPreview=true;
        MinimumSize=new(1024,680);
        ClientSize=new(1520,970);
        if(capture==null)WindowState=FormWindowState.Maximized;
        else {FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;ClientSize=new(1600,1000);}
        Controls.AddRange([canvas,top,bottom,inspector]);
        inspector.Draw=DrawInspector;
        inspector.DragAt=DragInspector;
        inspector.EndDrag=FinishEdit;
        if(capture==null){LoadPersonal();LoadYards();}
        top.Draw=Header;bottom.Draw=Shelf;
        canvas.Repaint=Render;
        canvas.MouseDown+=Pressed;canvas.MouseMove+=Moved;canvas.MouseUp+=Released;
        canvas.MouseWheel+=(_,e)=>Zoom(e.Delta>0?.87f:1/.87f,e.Location);
        canvas.MouseLeave+=(_,_)=>{if(yard!=null){prev=new(-1,-1);Redraw(false);}};
        canvas.MouseEnter+=(_,_)=>canvas.Focus();
        canvas.Resize+=(_,_)=>{Cam.Set(canvas.Width,canvas.Height);canvas.Invalidate();};
        bottom.MouseWheel+=(_,e)=>TurnPage(e.Delta>0?-1:1);
        KeyDown+=KeysDown;
        KeyUp+=(_,e)=>{if(e.KeyCode==Keys.Space)EndPreview();};
        Deactivate+=(_,_)=>EndPreview();
        Resize+=(_,_)=>Arrange();
        DpiChanged+=(_,_)=>Arrange();
        Shown+=(_,_)=>{
            try{
                gpu=new Gpu(canvas.Handle);
                Arrange();Preset(0);
                if(kora&&KoraRig.Available){place=District.KoraView;ToggleTown();}
                if(capture==null&&File.Exists(Path.Combine(folder,"layout.json")))s.Message="Saved layout available   ·   F9 to load";
                if(capture!=null)BeginInvoke(CaptureTest);
            }catch(Exception e){Fail(e);}
        };
        FormClosing+=(_,_)=>{gpu?.Dispose();gpu=null;foreach(var b in images.Values)b.Dispose();};
    }
    void Fail(Exception e){
        if(testDir!=null)File.WriteAllText(Path.Combine(testDir,"failure.txt"),e.ToString());
        else MessageBox.Show(this,e.Message,Text);
        Close();
    }
    void Arrange(){
        if(ClientSize.Width<20||ClientSize.Height<20)return;
        float scale=Min(DeviceDpi/96f,ClientSize.Width/1210f);
        top.ScaleBy=bottom.ScaleBy=scale;
        inspector.ScaleBy=scale;
        int a=(int)Round(64*scale),b=(int)Round((drawer?186:64)*scale);
        top.Bounds=new(0,0,ClientSize.Width,a);bottom.Bounds=new(0,ClientSize.Height-b,ClientSize.Width,b);
        int panel=EditingFace?(int)Round(310*scale):0;
        inspector.Visible=panel>0;
        inspector.Bounds=new(ClientSize.Width-panel,a,panel,Math.Max(1,ClientSize.Height-a-b));
        canvas.Bounds=new(0,a,ClientSize.Width-panel,Math.Max(1,ClientSize.Height-a-b));
    }
    void Redraw(bool geometry=true){
        dirty|=geometry;canvas.Invalidate();top.Invalidate();bottom.Invalidate();
        if(inspector.Visible)inspector.Invalidate();
    }
    void Render(){
        if(gpu==null||canvas.Width<3||canvas.Height<3||WindowState==FormWindowState.Minimized)return;
        Cam.Set(canvas.Width,canvas.Height);
        if(dirty){
            if(Cam.Town)gpu.Upload(new Scene(scratch,EditingFace||ViewingKora,fins,look,plots,yard,ViewingKora?stance:null));
            else gpu.Upload(new Scene(Home,Cam.Direction,s.Walls,s.Grid,s.Held,s.Okay,s.Line,0,CloseLights,s.Routes||previewUse,scratch,previewUse));
            dirty=false;
        }
        PreviewGarden();
        gpu.Draw(canvas.Width,canvas.Height,Cam,Home,s.Evening,s.Grid||s.Held!=null||s.Tool!=Tool.Select,s.Mode);
        gpu.Present();
    }
    Bitmap? Thumb(Kind k){
        if(gpu==null||canvas.Width<180||canvas.Height<112)return null;
        if(images.TryGetValue(k,out var b))return b;
        var a=Library.Get(k);
        Camera cam=new(){Span=Max(a.H+.45f*a.D,a.W*.68f+a.D*.37f)*1.24f,Angle=.44f,Elevation=.435f,At=new(0,a.H*.51f,0)};
        cam.Set(174,108);
        gpu.Upload(new Scene(k));gpu.Draw(174,108,cam,Home,false,false,0);
        images[k]=gpu.Capture();dirty=true;canvas.Invalidate();
        return images[k];
    }
    void Preset(int index){
        if(s.View!=4)viewBefore=s.Walls;
        s.Walls=index==4?2:s.View==4?viewBefore:0;
        s.View=index;Cam.Preset(Home,index,canvas.Width/(float)Math.Max(1,canvas.Height));
        Cam.Set(canvas.Width,canvas.Height);Redraw();
    }
    void Template(int t){
        s.Commit(t==3?Plan.Compact():Plan.Start(t==1,t==2),t==1?"Tiny home   ·   8 × 3":t==2?"Empty shell":t==3?"Bistro   ·   7 × 6":"Open house   ·   15 × 11");
        Preset(0);
    }
    void SelectTool(Tool t){
        s.Cancel();s.Tool=t;
        if(t!=Tool.Select)s.Message="Drag along floor edges";
        Redraw();
    }
    void History(bool undo){
        int w=Home.Width;
        if(s.History(undo)&&Home.Width!=w)Preset(0);else Redraw();
    }
    void CycleSnap(){
        s.Mode=(s.Mode+1)%4;
        s.Message=s.SnapName+" placement";
        Redraw(false);
    }
    void CycleWalls(){s.Walls=(s.Walls+1)%3; Redraw();}
    void CycleStyle(){
        Plan next=Home.Copy();next.Style=(Home.Style+1)%3;s.Commit(next,"Finish palette changed");Redraw();
    }
    void Stain(){
        if(s.Held is Item h){s.Held=h with {Tint=(h.Tint+1)%6};Redraw();}
        else CycleStyle();
    }
    void Rotate(){
        if(s.Held is not Item a)return;
        s.Held=a with {R=(a.R+1)&3};
        if(canvas.ClientRectangle.Contains(prev))s.Position(prev);
        Redraw();
    }
    void ToggleDrawer(){drawer=!drawer;Arrange();Redraw();}
    void TurnPage(int i){page=Math.Clamp(page+i,0,Math.Max(0,(Groups[group].Length-1)/Math.Max(shown,1)));bottom.Invalidate();}
    void Persist(bool save){
        try{
            if(save){s.Save(folder);s.Message="Saved locally   ·   F9 to reopen";}
            else{var layout=Plan.Decode(File.ReadAllText(Path.Combine(folder,"layout.json")));s.Commit(layout,"Saved layout loaded");Preset(0);}
        }catch(Exception e){s.Message=e is FileNotFoundException or DirectoryNotFoundException?"No saved home yet":"Could not "+(save?"save":"open")+" layout";}
        Redraw();
    }
    void Zoom(float step,Point mouse){
        if(EditingFace||ViewingKora){Cam.Span=Math.Clamp(Cam.Span*step,.22f,3.8f);Redraw(false);return;}
        float anchor=Cam.Town?Cam.At.Y:0;
        P before=Cam.Plane(mouse,anchor);Cam.Span=Math.Clamp(Cam.Span*step,Cam.Town?.61f:1.9f,Cam.Town?490f:25f);Cam.Set(canvas.Width,canvas.Height);
        P diff=before-Cam.Plane(mouse,anchor);Cam.At+=new V(diff.X,0,diff.Y);
        Cam.Set(canvas.Width,canvas.Height);Redraw(false);
    }
    void Pressed(object? sender,MouseEventArgs e){
        prev=origin=e.Location;
        drag=false;
        if(EditingFace&&e.Button==MouseButtons.Left){StartSculpt(e.Location);return;}
        if(Cam.Town)return;
        if(e.Button!=MouseButtons.Left)return;
        EndPreview();
        newClick=false;drag=false;
        if(s.Tool!=Tool.Select){s.From=Cam.Plane(e.Location,0);s.Trace(s.From.Value);}
        else if(s.Held==null){
            var v=s.PickAt(e.Location);
            if(v?.K==Kind.Pendant&&CloseLights)v=null;
            if(v==null){s.Message="";Redraw(false);return;}
            s.Pick(v);newClick=true;
        }else s.Position(e.Location,(ModifierKeys&Keys.Alt)!=0);
        Redraw();
    }
    void Moved(object? sender,MouseEventArgs e){
        if(gpu==null)return;
        float x=e.X-prev.X,y=e.Y-prev.Y;
        if(yard!=null&&e.Button==MouseButtons.None){var before=HoverTile();prev=e.Location;if(before!=HoverTile())Redraw(false);return;}
        prev=e.Location;
        if(Abs(e.X-origin.X)+Abs(e.Y-origin.Y)>5)drag=true;
        if(EditingFace&&e.Button==MouseButtons.Left){Sculpt(e.Location);return;}
        if(e.Button==MouseButtons.Right){
            var d=Cam.Direction;
            Cam.Angle-=x*.007f;Cam.Elevation=Math.Clamp(Cam.Elevation+y*.005f,EditingFace||ViewingKora?-.56f:.135f,1.5706f);
            var n=Cam.Direction;
            bool rebuild=(d.X<-.03f)!=(n.X<-.03f)||(d.Z<0)!=(n.Z<0);
            Cam.Set(canvas.Width,canvas.Height);Redraw(!Cam.Town&&rebuild);return;
        }
        if(e.Button==MouseButtons.Middle){
            if(EditingFace||ViewingKora){
                Cam.At+=new V(-x*Cos(Cam.Angle),y,x*Sin(Cam.Angle))*(Cam.Span/Cam.Height);
                Redraw(false);return;
            }
            P off=Cam.Plane(new(e.X-(int)x,e.Y-(int)y),0)-Cam.Plane(e.Location,0);
            Cam.At+=new V(off.X,0,off.Y);Cam.Set(canvas.Width,canvas.Height);Redraw(false);return;
        }
        if(Cam.Town)return;
        if(s.Tool!=Tool.Select){s.Trace(Cam.Plane(e.Location,0));Redraw();return;}
        if(s.Held!=null){
            if(e.Button==MouseButtons.Left&&newClick&&!drag)return;
            var old=s.Held;bool was=s.Okay;
            s.Position(e.Location,(ModifierKeys&Keys.Alt)!=0);
            if(old!=s.Held||was!=s.Okay)Redraw();
        }
    }
    void Released(object? sender,MouseEventArgs e){
        if(EditingFace){FinishEdit();return;}
        if(Cam.Town){
            if(yard!=null){
                if(!drag&&e.Button==MouseButtons.Left)PaintGarden(e.Location);
                else if(!drag&&e.Button==MouseButtons.Right)CancelMove();
                return;
            }
            if(!drag&&e.Button==MouseButtons.Left&&place!=District.CherryView&&!ViewingKora){
                var ground=Cam.Plane(e.Location,0);
                var garden=District.Homes.FirstOrDefault(l=>ground.X>=l.YardX&&ground.X<l.YardX+12&&ground.Y>=l.YardZ&&ground.Y<l.YardZ+8);
                if(garden!=null){currentPlot=garden;EditGarden();return;}
                P pos=Cam.Plane(e.Location,2);
                var lot=District.Lots.MinBy(v=>P.Distance(new(v.MidX,v.MidZ),pos))!;
                if(lot.Near(pos.X,pos.Y,1.55f)){
                    if(lot.Name=="Neoni House"&&place==1){ToggleTown();return;}
                    if(lot.Owner!=null)currentPlot=lot;
                    place=lot.Name=="Neoni House"?1:-1;
                    Cam.At=new(lot.MidX,2.1f,lot.MidZ);Cam.Span=Max(16,lot.W*1.35f);
                    Cam.Angle=lot.North?3.48f:.36f;Cam.Elevation=.58f;
                    s.Message=lot.Name;Redraw(false);
                }
            }
            return;
        }
        if(e.Button==MouseButtons.Right){
            if(Abs(e.X-origin.X)+Abs(e.Y-origin.Y)<5){s.Cancel();Redraw();}
            return;
        }
        if(e.Button!=MouseButtons.Left)return;
        if(!canvas.ClientRectangle.Contains(e.Location)){s.Cancel();Redraw();return;}
        if(s.Tool!=Tool.Select&&s.From!=null){s.Trace(Cam.Plane(e.Location,0));s.ApplyLine();}
        else if(s.Held!=null&&(!newClick||drag)){s.Position(e.Location,(ModifierKeys&Keys.Alt)!=0);s.Place((ModifierKeys&Keys.Shift)!=0);}
        newClick=false;Redraw();
    }
    void KeysDown(object? sender,KeyEventArgs e){
        if(e.Alt)return;
        if(!e.Control&&e.KeyCode==Keys.T){ToggleTown();return;}
        if(Cam.Town){
            if(EditingFace&&ShapeKey(e))return;
            if(e.KeyCode==Keys.K&&KoraRig.Available){FocusPlace(District.KoraView);return;}
            if(!EditingFace&&!ViewingKora&&YardKey(e))return;
            if(e.KeyCode==Keys.Escape){ToggleTown();return;}
            if(e.KeyCode is >=Keys.D0 and <=Keys.D9){FocusPlace((e.KeyCode-Keys.D0+9)%10);return;}
            if(!ViewingKora&&e.KeyCode==Keys.F){fins=!fins;Redraw();return;}
            if(e.KeyCode is not (Keys.Q or Keys.E or Keys.N or Keys.Oemplus or Keys.OemMinus or Keys.Add or Keys.Subtract or Keys.F11))return;
        }
        if(e.Control){
            if(e.KeyCode==Keys.Z)History(!e.Shift);
            if(e.KeyCode==Keys.Y)History(false);
            if(e.KeyCode==Keys.S)Persist(true);
            if(e.KeyCode==Keys.D){s.CopyItem();Redraw();}
            return;
        }
        switch(e.KeyCode){
            case Keys.Space:
                if(previewUse||s.Held!=null||s.Tool!=Tool.Select)return;
                previewUse=true;break;
            case Keys.Escape:s.Cancel();break;
            case Keys.Delete: if(s.Held!=null&&!s.Fresh)s.Delete(s.Held);else s.Cancel();break;
            case Keys.R:Rotate();break;
            case Keys.B:ToggleDrawer();break;
            case Keys.G:s.Grid=!s.Grid;break;
            case Keys.M:CycleSnap();break;
            case Keys.H:CycleWalls();break;
            case Keys.P:s.Routes=!s.Routes;break;
            case Keys.N:s.Evening=!s.Evening;break;
            case Keys.F5:Persist(true);break;
            case Keys.F9:Persist(false);break;
            case Keys.F1:Help();break;
            case Keys.F11:full=!full;FormBorderStyle=full?FormBorderStyle.None:FormBorderStyle.Sizable;WindowState=FormWindowState.Maximized;break;
            case Keys.C:Stain();break;
            case Keys.Q:Cam.Angle-=PI/4;break;
            case Keys.E:Cam.Angle+=PI/4;break;
            case Keys.Oemplus:case Keys.Add:Zoom(.8f,new(canvas.Width/2,canvas.Height/2));break;
            case Keys.OemMinus:case Keys.Subtract:Zoom(1.25f,new(canvas.Width/2,canvas.Height/2));break;
            case >=Keys.D1 and <=Keys.D5:Preset(e.KeyCode-Keys.D1);break;
            default:return;
        }
        e.Handled=true;Redraw();
    }
    void Help()=>MessageBox.Show(this,
        "Click an item to move it. Click again to place it, or drag and release. Right-click or Esc cancels.\n\n"+
        "R  Rotate     C  Recolour     Delete  Remove     Ctrl+D  Copy\nShift  Repeat placement     Alt  Free placement\nM  Snap size     G  Grid     H  Walls     P  Walking space and access tiles\n\n"+
        "Right drag  Orbit     Middle drag  Pan     Wheel  Zoom\nQ / E  Turn     1–5  Views     N  Lighting     B  Catalogue\n\n"+
        "Choose a wall tool and drag along tile edges. Keep a tile free for doors, seating and chair pull-out.\nPlace small items on clear worktops and tables. Wall fittings snap to solid walls.\n\n"+
        "Hold Space to pull chairs out and open room doors. T switches to Town.\n\n"+
        "Ctrl+Z / Ctrl+Y  Undo / Redo     F5  Save     F9  Load\nF11  Full screen     F1  Controls","neoniWorld  ·  Controls");
}
