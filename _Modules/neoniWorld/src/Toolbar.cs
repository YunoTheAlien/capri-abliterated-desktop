using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
namespace NeoniWorld;
sealed partial class Window {
    static readonly Color Pine=Color.FromArgb(29,63,54),Mint=Color.FromArgb(200,233,208),Paper=Color.FromArgb(249,249,241),
        Rust=Color.FromArgb(172,73,43),Oat=Color.FromArgb(232,233,222),Sub=Color.FromArgb(78,98,87);
    static readonly string[] Views=["Home","Kitchen","Dining","Lounge","Plan"];
    static readonly string[] GroupsText=["Kitchen","Dining","Lounge","Wall fittings","Details","Build"];
    static readonly Kind[][] Groups=[
        Enum.GetValues<Kind>().Where(k=>k<=Kind.Bar).ToArray(),
        [Kind.Table,Kind.Bistro,Kind.Chair,Kind.Bench,Kind.Bar,Kind.Stool,Kind.Plates,Kind.Vase,Kind.Pendant,Kind.Sideboard],
        Enum.GetValues<Kind>().Where(k=>k>=Kind.Sofa&&k<=Kind.Sideboard).ToArray(),
        Enum.GetValues<Kind>().Where(Library.Wall).ToArray(),
        Enum.GetValues<Kind>().Where(Library.Prop).ToArray(),[]];
    static void Fill(Graphics g,RectangleF r,Color col,float corner=9){
        using var brush=new SolidBrush(col);using var path=new GraphicsPath();
        float b=Min(corner*2,Min(r.Width,r.Height));
        path.AddArc(r.Left,r.Top,b,b,180,90);path.AddArc(r.Right-b,r.Top,b,b,270,90);
        path.AddArc(r.Right-b,r.Bottom-b,b,b,0,90);path.AddArc(r.Left,r.Bottom-b,b,b,90,90);
        path.CloseFigure();g.FillPath(brush,path);
    }
    static void Label(Graphics g,string value,RectangleF r,float size,Color color,bool bold=false,bool left=false){
        using var font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        using var brush=new SolidBrush(color);
        using var sf=new StringFormat{Alignment=left?StringAlignment.Near:StringAlignment.Center,LineAlignment=StringAlignment.Center,
            FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter};
        g.DrawString(value,font,brush,r,sf);
    }
    static void Button(Strip bar,Graphics g,float x,float y,float w,string name,Action f,bool active=false,float h=34,bool quiet=false){
        RectangleF r=new(x,y,w,h);bool hover=bar.Hit(r,f);
        if(hover||active||!quiet)Fill(g,r,active?Pine:hover?Mint:Oat,9);
        Label(g,name,r,14,active?Color.White:Pine,true);
    }
    void Header(Strip b,Graphics g,float w){
        g.Clear(Paper);
        using var dot=new SolidBrush(Color.FromArgb(238,145,86));g.FillEllipse(dot,17,13,38,38);
        using var pen=new Pen(Pine,3.3f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};
        g.DrawLines(pen,new Point[]{new(24,33),new(36,23),new(48,33)});
        g.DrawLines(pen,new Point[]{new(27,31),new(27,42),new(34,42),new(34,35),new(39,35),new(39,42),new(45,42),new(45,31)});
        Label(g,"neoniWorld",new(63,5,148,34),22,Pine,true,true);
        if(Cam.Town){
            Label(g,"Neoni Town",new(65,32,148,23),12,Sub,false,true);
            Button(b,g,204,14,112,"Home studio",ToggleTown,true,36);
            int views=KoraRig.Available?District.Views.Length:District.KoraView;
            for(int j=0;j<views;j++){
                int idx=j;
                if(idx==District.CherryView&&!Scene.HasCherry)continue;
                float step=(w-336)/views;
                Button(b,g,327+step*j,14,step-1,District.Views[j],()=>FocusPlace(idx),place==j,36,true);
            }
            return;
        }
        Label(g,$"{Home.Width} × {Home.Depth}   /   {Home.Items.Count} pieces",new(65,32,151,23),12,Sub,false,true);
        for(int i=0;i<Views.Length;i++){int j=i;Button(b,g,206+74*i,14,73,Views[i],()=>Preset(j),s.View==i,36,true);}
        Button(b,g,577,14,66,"Town",ToggleTown,false,36);
        float x=w-559;
        Button(b,g,x,15,97,s.WallName,CycleWalls);
        Button(b,g,x+103,15,74,s.Evening?"Dusk":"Day",()=>{s.Evening=!s.Evening;Redraw(false);});
        Button(b,g,x+183,15,78,"Undo",()=>History(true),false,34,true);
        Button(b,g,x+262,15,74,"Redo",()=>History(false),false,34,true);
        Button(b,g,x+345,15,75,"Load",()=>Persist(false));
        Button(b,g,x+426,15,70,"Save",()=>Persist(true),true);
        Button(b,g,x+502,15,36,"?",Help);
    }
    void PoseKora(Stance pose){
        if(pose!=Stance.T&&Cam.Span<1.45f){
            var angle=Cam.Angle;
            FrameKora(0);
            Cam.Angle=angle;
        }
        stance=pose;
        Redraw();
    }
    void FrameKora(int view){
        District.Focus(Cam,District.KoraView,canvas.Width/(float)Math.Max(1,canvas.Height));
        Cam.Angle=view switch{1=>PI/2,2=>PI,_=>0};
        if(view==3){
            stance=Stance.T;
            Cam.At=Scene.AtMarket(new(0,1.66f,.05f));
            Cam.Span=.64f;
        }
        Redraw(view==3);
    }
    void Shelf(Strip b,Graphics g,float w){
        g.Clear(Paper);
        if(Cam.Town){
            if(EditingFace){ShapeBar(b,g,w);return;}
            if(ViewingKora){
                Label(g,"Kora",new(18,12,66,40),17,Pine,true,true);
                foreach(var pose in Enum.GetValues<Stance>())
                    Button(b,g,88+82*(int)pose,15,76,pose==Stance.T?"T-pose":pose.ToString(),()=>PoseKora(pose),stance==pose);
                if(w>1150)Label(g,"Right drag to orbit    ·    Wheel to zoom",new(500,12,w-906,40),13,Sub);
                string[] cameras=["Front","Side","Back","Face"];
                for(int i=0;i<cameras.Length;i++){
                    int view=i;
                    Button(b,g,w-387+i*93,15,86,cameras[i],()=>FrameKora(view));
                }
                return;
            }
            if(yard!=null){YardBar(b,g,w);return;}
            Label(g,place<0?s.Message:District.Views[place],new(20,12,164,40),16,Pine,true,true);
            Label(g,"Click a plot to edit    ·    Right drag to orbit    ·    Middle drag to pan    ·    Wheel to zoom",new(179,12,w-657,40),13,Sub);
            Button(b,g,w-463,15,164,currentPlot.Owner+"’s plot    Y",()=>EditGarden(),true);
            if(Scene.HasCherry)Button(b,g,w-291,15,144,fins?"Fin + tail    On":"Fin + tail    Off",()=>{fins=!fins;Redraw();});
            Button(b,g,w-137,15,114,s.Evening?"Dusk":"Day",()=>{s.Evening=!s.Evening;Redraw(false);});
            return;
        }
        Button(b,g,18,14,96,drawer?"Hide   B":"Items   B",ToggleDrawer,true,36);
        float x=125;
        foreach(var j in Enumerable.Range(0,Groups.Length)){
            float n=j==3?107:82;
            Button(b,g,x,14,n-3,GroupsText[j],()=>{
                s.Cancel();group=j;page=0;drawer=true;Arrange();Redraw();
            },drawer&&group==j,36,true);
            x+=n;
        }
        Button(b,g,w-552,14,96,s.SnapName,CycleSnap);
        Button(b,g,w-451,14,65,"Grid",()=>{s.Grid=!s.Grid;Redraw(false);},s.Grid);
        Button(b,g,w-381,14,70,"Paths",()=>{s.Routes=!s.Routes;Redraw();},s.Routes);
        Button(b,g,w-306,14,91,s.Held==null?"Palette":"Colour",Stain);
        Button(b,g,w-210,14,85,"Rotate",Rotate);
        Button(b,g,w-120,14,101,s.Held!=null&&!s.Fresh?"Remove":"Cancel",()=>{
            if(s.Held!=null&&!s.Fresh)s.Delete(s.Held);else s.Cancel();Redraw();
        });
        if(!drawer)return;
        if(group==5){
            string[] names=["Select","Wall","Window","Door","Erase wall","Floor","Open house","Tiny 8 × 3","Empty shell","Bistro 7 × 6"];
            float width=(w-36)/names.Length;
            for(int i=0;i<names.Length;i++){
                int j=i;
                Button(b,g,18+i*width,67,width-8,names[i],()=>{
                    if(j<5)SelectTool((Tool)j);
                    else if(j==5){var p=Home.Copy();p.Floor=(Home.Floor+1)%3;s.Commit(p,"Floor changed");Redraw();}
                    else Template(j-6);
                },i<5&&(int)s.Tool==i,66);
            }
        }else{
            var items=Groups[group];
            shown=Math.Min(items.Length,(int)((w-118)/107));
            page=Math.Min(page,(items.Length-1)/shown);
            float width=Min((w-118)/shown,154);
            float start=w*.5f-shown*width*.5f;
            if(items.Length>shown){
                Button(b,g,15,76,34,"‹",()=>TurnPage(-1),false,48);
                Button(b,g,w-49,76,34,"›",()=>TurnPage(1),false,48);
            }
            for(int i=0;i<shown&&page*shown+i<items.Length;i++){
                var kind=items[page*shown+i];float left=start+i*width;
                var r=new RectangleF(left+3,57,width-6,92);
                bool hit=b.Hit(r,()=>{s.Choose(kind);Redraw();});
                bool selected=s.Held?.K==kind;
                Fill(g,r,selected?Pine:hit?Mint:Oat,11);
                var bmp=Thumb(kind);
                if(bmp!=null){
                    var img=new RectangleF(r.X+4,r.Y+4,r.Width-8,61);
                    using var path=new GraphicsPath();
                    path.AddRectangle(img);
                    g.DrawImage(bmp,img);
                }
                Label(g,Library.Get(kind).Name,new(r.X,122,r.Width,24),13,selected?Color.White:Pine,true);
            }
        }
        string msg=s.Message.Length>0?s.Message:group==5?"Drag a wall along an edge   ·   Undo restores the previous home":"Click to move or place   ·   Shift repeats   ·   Alt places freely";
        Label(g,msg,new(19,151,w*.48f,29),13,s.Held!=null&&!s.Okay?Rust:Sub,true,true);
        Label(g,"Right drag  Orbit      Middle drag  Pan      Wheel  Zoom      R  Rotate      Esc  Cancel      F1  Help",new(w-653,151,638,29),13,Sub);
    }
    void CaptureTest(){
        try{
            if(testDir==null||gpu==null)return;
            using var bmp=new Bitmap(ClientSize.Width,ClientSize.Height);
            using var g=Graphics.FromImage(bmp);
            void Bar(Strip b){
                using var part=new Bitmap(b.Width,b.Height);b.DrawToBitmap(part,b.ClientRectangle);
                g.DrawImageUnscaled(part,b.Location);
            }
            Bar(top);Bar(bottom);Render();
            gpu.Draw(canvas.Width,canvas.Height,Cam,Home,s.Evening,s.Grid,0);
            using var screen=gpu.Capture();g.DrawImageUnscaled(screen,canvas.Location);
            bmp.Save(Path.Combine(testDir,"studio.png"),ImageFormat.Png);
            void SaveView(string file){
                Bar(top);Bar(bottom);Render();
                if(inspector.Visible)Bar(inspector);
                gpu.Draw(canvas.Width,canvas.Height,Cam,Home,s.Evening,s.Grid,0);
                using var capture=gpu.Capture();g.DrawImageUnscaled(capture,canvas.Location);
                bmp.Save(Path.Combine(testDir,file+".png"),ImageFormat.Png);
            }
            string original=Home.Encode();
            KeysDown(this,new KeyEventArgs(Keys.Space));
            if(!previewUse)throw new InvalidOperationException("Preview");
            SaveView("clearance");EndPreview();
            ToggleTown();SaveView("town");
            FocusPlace(7);SaveView("map");FocusPlace(9);SaveView("mine");
            EditGarden();
            Point Tile(int x,int z)=>Cam.Screen(new(currentPlot.YardX+x+.5f,.04f,currentPlot.YardZ+z+.5f));
            var originalPlants=plots.Items.ToArray();
            brush=GardenKind.Coop;turn=2;prev=Tile(4,3);SaveView("garden");
            if(gpu.PlotTint!=1)throw new InvalidOperationException("Coop preview");
            PaintGarden(prev);
            if(plots.Items.Count!=originalPlants.Length+1)throw new InvalidOperationException("Place");
            brush=GardenKind.Move;PaintGarden(Tile(3,3));PaintGarden(Tile(5,3));
            if(plots.At("Cherry",new(5,3))?.Kind!=GardenKind.Coop)throw new InvalidOperationException("Move");
            GardenFile(true);PlotHistory(true);GardenFile(false);
            if(plots.At("Cherry",new(5,3))?.Kind!=GardenKind.Coop)throw new InvalidOperationException("Load");
            brush=GardenKind.Erase;PaintGarden(Tile(5,3));
            if(!plots.Items.SequenceEqual(originalPlants))throw new InvalidOperationException("Erase");
            EditGarden(1);prev=new(-1,-1);brush=GardenKind.Crops;Cam.Angle=PI+.41f;Cam.Elevation=.709f;Cam.Span=11.6f;SaveView("farm");EndGarden();
            if(Scene.HasCherry){
                FocusPlace(District.CherryView);SaveView("resident");
                origin=Cam.Screen(Scene.AtMarket(new(.048f,1.474f,.098f)));
                StartSculpt(origin);Sculpt(new(origin.X+25,origin.Y-18));FinishEdit();
                if(look.Values[6]<=0||look.Values[7]<=0)throw new InvalidOperationException("Eye drag");
                FaceFile(true);StepLook(true);
                if(look.Values[6]!=0)throw new InvalidOperationException("Undo");
                FaceFile(false);if(look.Values[6]==0)throw new InvalidOperationException("Load face");
                for(int i=0;i<Looks.Outlines.Length;i++)ApplyOutline(i);
                if(look.Values[0]>=0||look.Values[6]<=0)throw new InvalidOperationException("Outline");
                SwitchTab(2);PortraitView(2);SaveView("profile");
                look=new();SwitchTab(3);SaveView("body");
                int withTail=scratch.Count;
                KeysDown(this,new KeyEventArgs(Keys.F));Render();
                if(scratch.Count>=withTail)throw new InvalidOperationException("Attachments");
                KeysDown(this,new KeyEventArgs(Keys.F));
            }
            if(KoraRig.Available){
                KeysDown(this,new KeyEventArgs(Keys.K));
                if(!ViewingKora)throw new InvalidOperationException("Kora studio");
                for(int i=0;i<4;i++){FrameKora(i);SaveView("kora-"+i);}
                PoseKora(Stance.Bend);
                if(Cam.Span<2)throw new InvalidOperationException("Pose outside face frame");
                FrameKora(0);
                foreach(var pose in Enum.GetValues<Stance>().Skip(1)){
                    PoseKora(pose);Cam.Angle=pose==Stance.Stand?0:.81f;SaveView("kora-"+pose);
                }
                FocusPlace(0);Render();
            }
            ToggleTown();
            if(original!=Home.Encode()||s.Undo.Count!=0)throw new InvalidOperationException("Preview changed layout");
            RunDemoChecks();
            File.WriteAllText(Path.Combine(testDir,"ui-check.txt"),"Passed");
            Close();
        }catch(Exception e){Fail(e);}
    }
    void RunDemoChecks(){
        Preset(4);
        string layout=Home.Encode();
        s.Choose(Kind.Bin);
        var closed=Cam.Screen(new(8.5f,0,.5f));
        s.Position(closed,true);
        if(s.Okay||s.Place()||Home.Encode()!=layout)throw new InvalidOperationException("Free placement blocked the doorway");
        s.Cancel();
        var chair=Home.Items.First(v=>v.K==Kind.Chair);
        Point start=Cam.Screen(new(chair.X,.5f,chair.Z));
        Point end=Cam.Screen(new(7.5f,0,7.5f));
        Pressed(this,new(MouseButtons.Left,1,start.X,start.Y,0));
        Moved(this,new(MouseButtons.Left,0,end.X,end.Y,0));
        Released(this,new(MouseButtons.Left,1,end.X,end.Y,0));
        if(Home.Items.First(v=>v.Id==chair.Id).X!=7.5f)throw new InvalidOperationException("Chair drag failed");
        History(true);
        if(Home.Items.First(v=>v.Id==chair.Id)!=chair)throw new InvalidOperationException("Undo failed");
        Template(1);Preset(1);Render();Template(2);Preset(4);Render();Template(3);s.Routes=true;Preset(4);Render();
        var before=Home.Encode();ToggleTown();Render();FocusPlace(7);Render();FocusPlace(8);Render();ToggleTown();Render();
        if(Cam.Town||Home.Encode()!=before)throw new InvalidOperationException("Town changed the plan");
    }
}
