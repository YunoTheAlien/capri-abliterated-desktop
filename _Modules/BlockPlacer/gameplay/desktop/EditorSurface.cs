using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    double zoom=1,tilt=6,treePosition;
    Vector pan;
    bool treeOpen=true,toolsOpen=true;
    internal IReadOnlySet<string> SelectedBones=>selection;
    static string Label(string id,WearSettings rig)=>id switch{
        "base"=>"Base","pack"=>"Backpack","ear_left"=>"Left ear","ear_right"=>"Right ear","bunny"=>"Bunny",
        _ when id.StartsWith("dragon")=>"Tail "+id[6..],
        _ when id.StartsWith("tail")=>"Tail "+id[4..],_=>rig.NameOf(id)};

    TextBox PartName(Node part,Action update){
        var field=new TextBox{Text=part.Title??part.Id,Tag=part,MaxLength=Node.MaxTitle,
            Background=Ink("1B120B"),Foreground=bright,BorderBrush=rim,CaretBrush=gold,
            FontSize=14,Padding=new Thickness(5,2,5,2),Margin=new Thickness(3),
            ToolTip=part.Anchor?"Rename anchor":"Rename joint"};
        AutomationProperties.SetName(field,"Part name");
        field.GotKeyboardFocus+=(_,_)=>field.SelectAll();
        field.PreviewKeyDown+=(_,e)=>{
            if(e.Key is not (Key.Escape or Key.Enter))return;
            if(e.Key==Key.Escape)field.Text=draft.NameOf(part.Id);
            e.Handled=true;Keyboard.ClearFocus();
        };
        field.LostKeyboardFocus+=(_,_)=>{
            if(field.Text==draft.NameOf(part.Id))return;
            if(!draft.Rename(part.Id,field.Text))Notice("Choose a unique part name");
            field.Text=draft.NameOf(part.Id);
            update();
        };
        return field;
    }

    internal void SelectBone(string id,int index,bool add,bool range)
    {
        if(range && !blockMode){
            var names=new List<string>();
            void Visit(string parent){
                foreach(var node in editorBones.Where(n=>n.Rule!=null && n.Parent==parent)){
                    names.Add(node.Name);Visit(node.Name);
                }
            }
            Visit("anchor");Visit("neck");Visit("spine");
            int a=names.IndexOf(selectedJoint),b=names.IndexOf(id);
            selection.Clear();
            foreach(var n in names.GetRange(Math.Min(a,b),Math.Abs(b-a)+1))selection.Add(n);
        }else if(!add || blockMode){selection.Clear();selection.Add(id);}
        else if(selection.Contains(id) && selection.Count>1){
            selection.Remove(id);id=selection.First();index=0;
        }else selection.Add(id);
        if(draft.IsAnchor(id))blockMode=false;
        selectedJoint=id;block=index;Rebuild();
    }

    void SelectFromEditor(string id,int index)
    {
        var keys=IsActive?Keyboard.Modifiers:ModifierKeys.None;
        SelectBone(id,index,keys.HasFlag(ModifierKeys.Control),keys.HasFlag(ModifierKeys.Shift));
    }

    internal void ZoomAt(Vector cursor,double factor)
    {
        var old=zoom;
        zoom=Math.Clamp(zoom*factor,.55,8);
        pan=cursor+(pan-cursor)*(zoom/old);
    }

    void OpenEditorSurface()
    {
        var off=Invisible();
        var parts=draft.Parts(off);
        editorBones=draft.Bones(off);
        var links=editorBones.Where(b=>b.Rule!=null).ToList();
        var stage=RigStage(draft,parts,editorBones,links);
        var rootPanel=new DockPanel();
        rootPanel.Resources[typeof(ScrollBar)]=FindResource("FieldScroll");
        var top=new DockPanel{Margin=new Thickness(4,0,4,3)};
        void Right(string text,Action click,bool on=false){
            var button=text switch{
                "Save"=>PictureButton(Sprite("common-actions",6,21),"Save",click),
                "Cancel"=>PictureButton(Sprite("common-actions",7,19),"Close",click),
                _=>Small(text,click,on)};
            if(text is not ("Save" or "Cancel"))button.Padding=new Thickness(9,4,9,4);
            DockPanel.SetDock(button,Dock.Right);top.Children.Add(button);
        }
        Right("Save",()=>{if(draft.IsBlock?SaveBlock():StoreSettings(draft))LeaveEditor();},true);
        Right("Cancel",LeaveEditor);
        if(!draft.IsBlock)Right(walking?"Stand":"Walk",()=>{walking=!walking;Rebuild();});
        Right("Animate",()=>StartStudio(true));
        Right("Tools",()=>{toolsOpen=!toolsOpen;Rebuild();},toolsOpen);
        Right("Parts",()=>{treeOpen=!treeOpen;Rebuild();},treeOpen);
        top.Children.Add(Text(draft.IsBlock?"BLOCK EDITOR":"GEAR EDITOR",17,bright,true));
        DockPanel.SetDock(top,Dock.Top);rootPanel.Children.Add(top);
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new(){Width=treeOpen?new GridLength(.22,GridUnitType.Star):new GridLength(0),MaxWidth=232,MinWidth=treeOpen?164:0});
        grid.ColumnDefinitions.Add(new(){Width=new GridLength(.55,GridUnitType.Star)});
        grid.ColumnDefinitions.Add(new(){Width=toolsOpen?new GridLength(.32,GridUnitType.Star):new GridLength(0),MaxWidth=375,MinWidth=toolsOpen?279:0});
        void ColumnAt(UIElement item,int position){
            var plate=Plate(item,6);Grid.SetColumn(plate,position);grid.Children.Add(plate);
        }
        void SelectGroup(IEnumerable<Explorer.Bone> members,string? active=null){
            selection.Clear();selection.UnionWith(members.Select(b=>b.Name));
            selectedJoint=active??selection.First();block=0;blockMode=false;Rebuild();
        }
        var branchButtons=new Dictionary<string,Button>();
        void RefreshNames(){
            foreach(var b in links){
                if(!branchButtons.TryGetValue(b.Name,out var button))continue;
                button.Content=Label(b.Name,draft);
                var source=b.Parent switch{"anchor"=>draft.IsBlock?"Block":"Hips","neck"=>"Head","spine"=>"Back",_=>Label(b.Parent!,draft)};
                button.ToolTip=source+"  →  "+button.Content;
            }
        }
        if(treeOpen){
            var tree=new DockPanel();
            var title=Text("PARTS",14,gold,true);DockPanel.SetDock(title,Dock.Top);tree.Children.Add(title);
            var foot=new StackPanel();
            void Append(bool anchor){
                string id=draft.Add(selectedJoint,anchor);
                selectedJoint=id;selection.Clear();selection.Add(id);
                blockMode=false;block=0;treePosition=double.MaxValue;Rebuild();
            }
            var add=new UniformGrid{Columns=2,IsEnabled=draft.Nodes.Count<32};
            add.Children.Add(Small("+ Anchor",()=>Append(true)));
            add.Children.Add(Small("+ Joint",()=>Append(false)));
            add.Children.Add(Small("+ Point",()=>{
                var id=draft.AddPoint(selectedJoint);
                treePosition=double.MaxValue;SelectBone(id,0,false,false);
            }));
            var split=Small("+ Split",()=>{
                var pair=draft.Split(selectedJoint);
                blockMode=false;treePosition=double.MaxValue;
                SelectGroup(draft.Bones(off).Where(b=>pair.Contains(b.Name)),pair[1]);
            });
            split.ToolTip="Add two joints at the same pivot";
            split.IsEnabled=draft.Nodes.Count<=30;add.Children.Add(split);
            foreach(Button action in add.Children){
                action.Margin=new Thickness(1,3,1,3);action.Padding=new Thickness(2,1,2,1);
            }
            foot.Children.Add(add);
            if(draft.Nodes.Any(n=>n.Id==selectedJoint)){
                var remove=Small("Remove part",()=>{
                    var node=draft.Nodes.Single(n=>n.Id==selectedJoint);
                    draft.Nodes.Remove(node);draft.RemoveDrive(node.Id);draft.Blocks.Remove(node.Id);
                    SelectBone(node.Parent,0,false,false);
                });
                remove.IsEnabled=!draft.Nodes.Any(n=>n.Parent==selectedJoint);foot.Children.Add(remove);
            }
            DockPanel.SetDock(foot,Dock.Bottom);tree.Children.Add(foot);
            var list=new StackPanel();
            void Branch(Explorer.Bone b,int depth){
                // Keep branches legible even where the tree stops indenting on narrow windows.
                var row=new DockPanel{Margin=new Thickness(Math.Min(depth,4)*5,0,0,0)};
                if(depth>0){
                    var parent=Text("└",12,muted);parent.Margin=new Thickness(0,0,2,0);
                    row.Children.Add(parent);
                }
                var check=new CheckBox{IsChecked=selection.Contains(b.Name),VerticalAlignment=VerticalAlignment.Center,
                    Margin=new Thickness(1,0,3,0),ToolTip="Select together"};
                check.Click+=(_,_)=>SelectBone(b.Name,0,true,false);
                row.Children.Add(check);
                var button=branchButtons[b.Name]=Small("",()=>SelectFromEditor(b.Name,0),selection.Contains(b.Name));
                button.Margin=new Thickness(1);button.HorizontalContentAlignment=HorizontalAlignment.Left;
                button.FontSize=13;button.Padding=new Thickness(3,1,2,1);
                row.Children.Add(button);list.Children.Add(row);
                foreach(var child in links.Where(child=>child.Parent==b.Name))Branch(child,depth+1);
            }
            foreach(var group in links.Where(b=>b.Parent is "anchor" or "neck" or "spine").GroupBy(b=>b.Parent)){
                bool ears=group.Key=="neck";
                var children=new HashSet<string>();
                foreach(var b in links)if(b.Parent==group.Key || children.Contains(b.Parent!))children.Add(b.Name);
                var head=Small(draft.IsBlock?"Block":group.Key=="spine"?"Back  ›  Pack":ears?"Head  ›  Ears":"Hips  ›  Tail",()=>SelectGroup(links.Where(b=>children.Contains(b.Name))));
                head.ToolTip="Select the whole branch";head.Foreground=gold;
                list.Children.Add(head);
                foreach(var b in group)Branch(b,0);
            }
            RefreshNames();
            var scroll=new ScrollViewer{Content=list,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            scroll.ScrollToVerticalOffset(treePosition);
            scroll.ScrollChanged+=(_,_)=>{if(scroll.IsVisible)treePosition=scroll.VerticalOffset;};
            tree.Children.Add(scroll);ColumnAt(tree,0);
        }

        ColumnAt(stage,1);
        if(toolsOpen){
            var right=new DockPanel();
            var tabs=new UniformGrid{Columns=2};
            tabs.Children.Add(Small("Joint setup",()=>{blockMode=false;Rebuild();},!blockMode));
            var shape=Small("Block maker",()=>{
                blockMode=true;selection.Clear();selection.Add(selectedJoint);Rebuild();
            },blockMode);
            shape.IsEnabled=!draft.IsAnchor(selectedJoint);
            tabs.Children.Add(shape);
            DockPanel.SetDock(tabs,Dock.Top);right.Children.Add(tabs);
            var reset=Small("Reset selected",()=>{
                if(blockMode){draft.Blocks.Remove(selectedJoint);block=0;}
                else foreach(string id in selection)draft.RemoveDrive(id);
                Rebuild();
            });
            DockPanel.SetDock(reset,Dock.Bottom);right.Children.Add(reset);
            var pane=new StackPanel();
            if(selection.Count==1 && draft.Nodes.Find(n=>n.Id==selectedJoint) is {} custom)
                pane.Children.Add(PartName(custom,RefreshNames));
            else pane.Children.Add(Text(selection.Count==1?Label(selectedJoint,draft):selection.Count+" selected",15,bright,true));
            if(blockMode && !draft.IsAnchor(selectedJoint))Shape(pane,parts.Where(p=>p.Joint==selectedJoint).ToArray());
            else {
                if(selection.Count==1 && draft.Nodes.Find(n=>n.Id==selectedJoint) is {Interaction:not null} point)BlueprintControls(pane,point);
                Motion(pane);
            }
            right.Children.Add(new ScrollViewer{Content=pane,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            ColumnAt(right,2);
        }
        rootPanel.Children.Add(grid);overlay.Child=Floating(Plate(rootPanel),"Editor");
        if(fitting!.Active(walking))Animate();
    }

    DockPanel RigStage(WearSettings rig,List<Explorer.Box> parts,List<Explorer.Bone> bones,
        List<Explorer.Bone> links,Studio? maker=null)
    {
        var stage=new DockPanel();
        var surface=new Viewport3D{ClipToBounds=true,IsHitTestVisible=false};
        surface.Children.Add(new ModelVisual3D{Content=new AmbientLight(Colors.White)});
        int n=0;
        int selected=maker==null && blockMode?parts.FindIndex(p=>p.Joint==selectedJoint && n++==block):-1;
        var preview=fitting=new Fitting(surface,parts,PlayerAngle,rig.Drives,bones,selected);
        if(maker==null)preview.Advance(10,PlayerAngle,false);
        var wires=new Links(preview,links,maker?.Selected??selection);
        var field=new RigField(this,preview,wires,surface,maker);
        void Camera(){
            double w=Math.Max(1,field.ActualWidth),h=Math.Max(1,field.ActualHeight);
            double yaw=PlayerAngle*Math.PI/180,up=tilt*Math.PI/180;
            var eye=new Vector3D(Math.Sin(yaw)*Math.Cos(up),Math.Sin(up),Math.Cos(yaw)*Math.Cos(up));
            var xAxis=new Vector3D(Math.Cos(yaw),0,-Math.Sin(yaw));
            var yAxis=Vector3D.CrossProduct(eye,xAxis);
            double span=(rig.IsBlock?Math.Max(2.05,2.28*w/h):Math.Max(1.42,1.99*w/h))/zoom;
            var centre=new Point3D(0,.865,0)+(-xAxis*pan.X+yAxis*pan.Y)*span/w;
            surface.Camera=new OrthographicCamera(centre+eye*5,-eye,yAxis,span);
            wires.Frame(centre,xAxis,yAxis,w/span);
        }
        var directions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center};
        void Face(string label,double angle,double up=0)=>directions.Children.Add(Small(label,()=>{
            PlayerAngle=angle;tilt=up;pan=default;Camera();
            if(maker==null || maker.Testing){preview.Wake();Animate();}
        }));
        Face("Front",0);Face("Left",90);Face("Right",270);Face("Back",180);
        if(maker==null){Face("Top",0,89.9);Face("Under",0,-89.9);}
        directions.Children.Add(Small("Fit",()=>{zoom=1;pan=default;Camera();}));
        DockPanel.SetDock(directions,Dock.Bottom);stage.Children.Add(directions);
        if(maker!=null)maker.Attach(preview,wires);
        field.SizeChanged+=(_,_)=>Camera();
        field.Camera=Camera;
        field.MouseWheel+=(_,e)=>{
            var d=e.GetPosition(field)-new Point(field.ActualWidth/2,field.ActualHeight/2);
            ZoomAt(d,e.Delta>0?1.2:1/1.2);Camera();e.Handled=true;
        };
        // Siblings keep toolbar clicks out of field capture, orbit and posing.
        var layer=new Grid();
        layer.Children.Add(field);
        layer.Children.Add(field.Tools);
        stage.Children.Add(layer);return stage;
    }

    sealed class GridLines:FrameworkElement
    {
        protected override void OnRender(DrawingContext dc){
            var minor=new Pen(Ink("382B2117"),1);var major=new Pen(Ink("594C3F2E"),1);
            for(int n=0;n*16<Math.Max(ActualWidth,ActualHeight);n++){
                var pen=n%4==0?major:minor;
                double v=n*16+.5;
                dc.DrawLine(pen,new(v,0),new(v,ActualHeight));
                dc.DrawLine(pen,new(0,v),new(ActualWidth,v));
            }
        }
    }

    // The circle is the pivot. The arrow follows the bone's own transformed
    // reach, even when the next pivot has a separate mount offset.
    internal sealed class Links(Fitting fit,List<Explorer.Bone> chain,HashSet<string> selected):FrameworkElement
    {
        static readonly Brush dark=Ink("291708");
        static readonly Pen normal=new(Ink("FFF0C7"),1.8),active=new(Ink("FFCD39"),2.6),
            smallRing=new(normal.Brush,1.3),smallSelected=new(active.Brush,1.6),
            outline=new(dark,5),mount=new(Ink("CDB791"),1.5){DashStyle=DashStyles.Dash},
            edge=new(dark,.28){LineJoin=PenLineJoin.Round};
        static readonly Geometry head=Geometry.Parse("M 0,0 L -1,-0.54 -0.87,0 -1,0.54 Z");
        readonly HashSet<string?> parents=chain.Select(b=>b.Parent).ToHashSet();
        readonly MatrixTransform[] arrows=chain.Select(_=>new MatrixTransform()).ToArray();
        readonly Segment[] projected=new Segment[chain.Count];
        internal ReadOnlySpan<Segment> Projected=>projected;

        internal readonly record struct Segment(string Name,Point Pivot,Point Tip,Point Arrow,
            Vector Axis,double Size,double Radius,bool Rigid,bool TowardsCamera)
        {
            public Point HeadCentre=>Arrow-Axis*(Size*.55);
        }

        // Onion frames reuse the motion solver. Capture only the two
        // wire poses and restore the live frame before drawing or picking.
        static readonly Pen earlier=new(Ink("BA56E8DC"),2),later=new(Ink("D7FF816C"),2);
        readonly System.Numerics.Matrix4x4[] before=new System.Numerics.Matrix4x4[chain.Count],
            after=new System.Numerics.Matrix4x4[chain.Count];
        bool ghosts;
        internal void Shadows(AnimationClip? clip,int frame,AnimationClip? backdrop){
            ghosts=clip!=null;
            if(clip==null)return;
            void Capture(int n,System.Numerics.Matrix4x4[] poses){
                int t=clip.Loop?1+(n-1+clip.Frames)%clip.Frames:Math.Clamp(n,1,clip.Frames);
                fit.Motion.Seek(clip,t,backdrop);
                for(int i=0;i<chain.Count;i++)poses[i]=fit.Display(chain[i].Name);
            }
            Capture(frame-2,before);Capture(frame+2,after);
        }
        void Trace(DrawingContext dc,System.Numerics.Matrix4x4[] poses,Pen pen){
            for(int i=0;i<chain.Count;i++){
                var b=chain[i];
                var p=System.Numerics.Vector3.Transform(b.Pivot,poses[i]);
                var v=System.Numerics.Vector3.TransformNormal(b.Rule!.Reach,poses[i]);
                dc.DrawLine(pen,Screen(p),Screen(p+v));
                dc.DrawEllipse(null,pen,Screen(p),2,2);
            }
        }
        Point3D centre;
        Vector3D horizontal,vertical;
        public void Frame(Point3D at,Vector3D x,Vector3D y,double scale)
        {
            centre=at;horizontal=x*scale;vertical=y*scale;InvalidateVisual();
        }
        Point Screen(System.Numerics.Vector3 v){
            var d=new Point3D(v.X,v.Y,v.Z)-centre;
            return new(ActualWidth/2+Vector3D.DotProduct(d,horizontal),ActualHeight/2-Vector3D.DotProduct(d,vertical));
        }

        public string? At(Point p)
        {
            // Hit the same segments the player sees. At a shared end the next
            // pivot owns its ring, but the arrow belongs to the incoming bone.
            string? hit=null;
            double best=double.PositiveInfinity;
            foreach(var s in projected){
                double d=(p-s.Pivot).Length;
                // A rigid mount can share its centre with an attached joint.
                // The outer ring belongs to the mount, the inner to the joint.
                if(s.Rigid && d<s.Radius-1)d=s.Radius-1;
                if(d<=s.Radius+1 && d<best){best=d;hit=s.Name;}
            }
            if(hit!=null)return hit;
            foreach(var s in projected){
                var delta=p-s.Pivot;
                double along=Math.Clamp(Vector.Multiply(delta,s.Axis),0,(s.Arrow-s.Pivot).Length);
                double d=(delta-s.Axis*along).Length;
                if(d<=Math.Max(5,s.Size*.55) && d<best){best=d;hit=s.Name;}
            }
            return hit;
        }

        protected override void OnRender(DrawingContext dc)
        {
            if(ghosts){Trace(dc,before,earlier);Trace(dc,after,later);}
            var normalToView=Vector3D.CrossProduct(horizontal,vertical);
            for(int i=0;i<chain.Count;i++){
                var b=chain[i];
                var pose=fit.Display(b.Name);
                var v=System.Numerics.Vector3.Transform(b.Pivot,pose);
                var reach=System.Numerics.Vector3.TransformNormal(b.Rule!.Reach,pose);
                var pivot=Screen(v);
                var tip=Screen(v+reach);
                var parent=b.Parent==null?pivot:Screen(System.Numerics.Vector3.Transform(b.Pivot,fit.Display(b.Parent)));
                if((parent-pivot).Length>1)dc.DrawLine(mount,parent,pivot);
                bool rigid=b.Rule.Reach==System.Numerics.Vector3.Zero;
                var length=(tip-pivot).Length;
                var axis=length>0?(tip-pivot)/length:default;
                var pad=parents.Contains(b.Name)?Math.Min(6.8,length*.23):0;
                var radius=rigid?7:length<6?5:Math.Clamp(length*.13,1.6,4.2);
                var size=length<6?0:Math.Min(selected.Contains(b.Name)?13:11,(length-pad-radius)*.65);
                var facing=Vector3D.DotProduct(normalToView,new Vector3D(reach.X,reach.Y,reach.Z))>0;
                var s=projected[i]=new(b.Name,pivot,tip,tip-pad*axis,axis,size,radius,rigid,facing);
                if(size==0)continue;
                var pen=selected.Contains(s.Name)?active:normal;
                var end=s.Arrow-axis*(size*.67);
                dc.DrawLine(outline,pivot,end);
                dc.DrawLine(pen,pivot,end);
                var a=axis*size;
                arrows[i].Matrix=new Matrix(a.X,a.Y,-a.Y,a.X,s.Arrow.X,s.Arrow.Y);
                dc.PushTransform(arrows[i]);
                dc.DrawGeometry(dark,edge,head);
                dc.DrawGeometry(pen.Brush,null,head);
                dc.Pop();
            }

            // Paint pivots last to keep a legible dark centre over every shaft.
            foreach(var s in projected){
                double r=s.Radius;
                bool chosen=selected.Contains(s.Name);
                var pen=r<3?(chosen?smallSelected:smallRing):(chosen?active:normal);
                dc.DrawEllipse(dark,outline,s.Pivot,r,r);
                dc.DrawEllipse(dark,pen,s.Pivot,r,r);
                if(s.Size>0 || s.Rigid)continue;
                // Viewed end-on, show a point coming towards us or a cross receding.
                if(s.TowardsCamera)dc.DrawEllipse(pen.Brush,null,s.Pivot,2,2);
                else{
                    var x=new Vector(2,2);var y=new Vector(2,-2);
                    dc.DrawLine(pen,s.Pivot-x,s.Pivot+x);dc.DrawLine(pen,s.Pivot-y,s.Pivot+y);
                }
            }
        }
    }
}
