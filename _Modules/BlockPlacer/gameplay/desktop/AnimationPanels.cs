using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal sealed partial class Studio
    {
        readonly Dictionary<string,Button> joints=[];
        readonly Dictionary<Interpolation,Button> modes=[];
        readonly StackPanel library=new(),offset=new();
        readonly TextBlock heading=Text("",16,bright,true),counter=Text("",13,gold,true),joint=Text("",15,bright,true),
            detail=Text("",12,muted);
        readonly List<Action> updates=[];
        TextBox clipName=null!,length=null!,rate=null!,currentFrame=null!;
        Button filter=null!,undo=null!,redo=null!,paste=null!,play=null!,loop=null!,delete=null!,remove=null!;
        Timeline timeline=null!;
        bool updating;

        string JointTitle(string id)=>id switch{
            "anchor"=>rig.IsBlock?"Origin":"Hips","lowerTorso"=>"Lower torso","spine"=>"Chest","neck"=>"Head",
            "leftShoulder"=>"Left shoulder","rightShoulder"=>"Right shoulder",
            "leftElbow"=>"Left elbow","rightElbow"=>"Right elbow",
            "leftHip"=>"Left hip","rightHip"=>"Right hip",
            "leftKnee"=>"Left knee","rightKnee"=>"Right knee",_=>Label(id,rig)};

        static void Light(Button b,bool on){
            if(on==(b.Background==chosen))return;
            if(on){b.Background=chosen;b.BorderBrush=gold;b.Foreground=gold;}
            else{b.ClearValue(BackgroundProperty);b.ClearValue(BorderBrushProperty);b.ClearValue(ForegroundProperty);}
        }
        static Button Tool(string title,Action action,string tip=""){
            var b=Small(title,action);
            b.Margin=new Thickness(2);b.Padding=new Thickness(6,1,6,1);b.FontSize=13;
            if(tip.Length>0)b.ToolTip=tip;
            return b;
        }
        static Button NamedRow(string title,Action action){
            var row=Tool("",action);
            row.Content=new TextBlock{Text=title,TextTrimming=TextTrimming.CharacterEllipsis};
            row.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            AutomationProperties.SetName(row,title);
            return row;
        }
        // Keep transport symbols legible at the compact window size.
        internal static readonly Geometry playShape=Geometry.Parse("M 4,1 L 17,9 4,17 Z"),
            pauseShape=Geometry.Parse("M 3,1 H 8 V 17 H 3 Z M 12,1 H 17 V 17 H 12 Z"),
            jumpShape=Geometry.Parse("M 1,1 H 4 V 17 H 1 Z M 17,1 L 5,9 17,17 Z"),
            stepShape=Geometry.Parse("M 12,1 L 4,9 12,17 14.5,14.5 9,9 14.5,3.5 Z"),
            undoShape=Geometry.Parse("M 9,1 L 0,8 9,15 9,10 Q 16,10 19,17 Q 19,6 9,6 Z");
        static void Describe(Button button,string action,string shortcut){
            button.ToolTip=action+"  ·  "+shortcut;
            AutomationProperties.SetName(button,action+", "+shortcut);
            ToolTipService.SetInitialShowDelay(button,260);
        }
        static Button Symbol(Geometry glyph,string name,string shortcut,Action action,bool reverse=false){
            var image=new System.Windows.Shapes.Path{Data=glyph,Width=18,Height=14,Stretch=Stretch.Uniform,
                Fill=bright,IsHitTestVisible=false,RenderTransformOrigin=new(.5,.5)};
            if(reverse)image.RenderTransform=new ScaleTransform(-1,1);
            var button=Pick(image,action);
            button.Width=28;button.MinHeight=26;button.Padding=new Thickness(0);button.Margin=new Thickness(2);
            Describe(button,name,shortcut);
            return button;
        }

        static void DockAt(DockPanel parent,UIElement item,Dock edge){
            DockPanel.SetDock(item,edge);parent.Children.Add(item);
        }
        static ScrollViewer Scroll(UIElement item)=>new(){Content=item,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        static Grid Row(params UIElement[] controls){
            var line=new Grid();
            for(int i=0;i<controls.Length;i++){
                line.ColumnDefinitions.Add(new());Grid.SetColumn(controls[i],i);line.Children.Add(controls[i]);
            }
            return line;
        }
        TextBox Input(string name,int size,Action<string> commit){
            var box=new TextBox{FontSize=13,Background=Ink("1B120B"),Foreground=bright,BorderBrush=rim,
                Padding=new Thickness(4,2,4,2),VerticalContentAlignment=VerticalAlignment.Center,
                Margin=new Thickness(3),MaxLength=size,CaretBrush=gold,ToolTip=name,MinHeight=25};
            AutomationProperties.SetName(box,name);
            string original="";
            box.GotKeyboardFocus+=(_,_)=>{Pause();original=box.Text;box.SelectAll();};
            box.LostKeyboardFocus+=(_,_)=>{
                if(box.Text==original)return;
                string value=box.Text.Trim();box.Text=original;
                commit(value);
            };
            box.PreviewKeyDown+=(_,e)=>{
                if(e.Key==Key.Escape)box.Text=original;
                bool save=e.Key==Key.S && Keyboard.Modifiers==ModifierKeys.Control;
                if(!save && e.Key is not (Key.Enter or Key.Escape))return;
                e.Handled=true;Keyboard.ClearFocus();
                if(save)Save();
            };
            return box;
        }

        void Build(DockPanel stage){
            View.Resources.MergedDictionaries.Add(new ResourceDictionary{
                Source=new Uri("/BlockPlacer;component/AnimationControls.xaml",UriKind.Relative)});
            View.PreviewMouseDown+=(_,e)=>{
                if(Keyboard.FocusedElement is TextBox box && !box.IsMouseOver)Keyboard.ClearFocus();
            };
            var page=new DockPanel();
            View.Children.Add(Plate(page,4));
            var top=new DockPanel{Margin=new Thickness(2,0,2,0)};
            DockAt(page,top,Dock.Top);
            var main=new Grid();
            main.RowDefinitions.Add(new(){Height=new GridLength(1.65,GridUnitType.Star),MinHeight=164});
            main.RowDefinitions.Add(new(){Height=new GridLength(6)});
            main.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star),MinHeight=134});
            page.Children.Add(main);
            var split=new GridSplitter{Height=6,HorizontalAlignment=HorizontalAlignment.Stretch,Background=Ink("533A24"),
                ResizeDirection=GridResizeDirection.Rows,ResizeBehavior=GridResizeBehavior.PreviousAndNext,
                ToolTip="Resize the timeline",Cursor=Cursors.SizeNS};
            Grid.SetRow(split,1);main.Children.Add(split);
            var workspace=new Grid();
            main.Children.Add(workspace);
            var list=Plate(Library(),4);
            var tools=Plate(Scroll(Inspector()),5);
            var widths=new[]{new ColumnDefinition(),new ColumnDefinition(),new ColumnDefinition()};
            foreach(var col in widths)workspace.ColumnDefinitions.Add(col);
            void SizeDock(int i,FrameworkElement pane,bool show){
                var column=widths[i];pane.Visibility=show?Visibility.Visible:Visibility.Collapsed;
                column.MinWidth=show?(i==0?155:203):0;column.MaxWidth=i==0?285:340;
                column.Width=show?new GridLength(i==0?.36:.48,GridUnitType.Star):new GridLength(0);
            }
            SizeDock(0,list,true);SizeDock(2,tools,true);
            workspace.Children.Add(list);
            var middle=Plate(stage,3);Grid.SetColumn(middle,1);workspace.Children.Add(middle);
            Grid.SetColumn(tools,2);workspace.Children.Add(tools);
            void Toggle(string title,Action<bool> apply){
                bool show=true;
                Button b=null!;
                b=Tool(title,()=>{show=!show;Light(b,show);apply(show);});
                Light(b,true);DockAt(top,b,Dock.Right);
            }
            DockAt(top,PictureButton(Sprite("common-actions",7,19),"Close",Close),Dock.Right);
            var save=PictureButton(Sprite("common-actions",6,21),"Save",()=>Save());Light(save,true);DockAt(top,save,Dock.Right);
            DockAt(top,redo=Symbol(undoShape,"Redo","Ctrl+Y",()=>History(true),true),Dock.Right);
            DockAt(top,undo=Symbol(undoShape,"Undo","Ctrl+Z",()=>History(false)),Dock.Right);
            Toggle("Inspector",show=>SizeDock(2,tools,show));
            Toggle("Library",show=>SizeDock(0,list,show));
            heading.TextTrimming=TextTrimming.CharacterEllipsis;
            heading.SizeChanged+=(_,_)=>UpdateHeading();
            top.Children.Add(heading);
            var lower=Plate(Transport(),3);Grid.SetRow(lower,2);main.Children.Add(lower);
        }

        DockPanel Library(){
            var left=new DockPanel();
            var header=new DockPanel();
            DockAt(header,Symbol(sendShape,"Export clip","Save a .bpclip copy",()=>ChooseFile(true)),Dock.Right);
            DockAt(header,Symbol(takeShape,"Import clip","Open a .bpclip copy",()=>ChooseFile(false)),Dock.Right);
            header.Children.Add(Text("CLIPS",13,gold,true));
            DockAt(left,header,Dock.Top);
            var actions=new WrapPanel();
            actions.Children.Add(Tool("New",()=>AddClip(false)));
            actions.Children.Add(Tool("Duplicate",()=>AddClip(true)));
            remove=Tool("−",RemoveClip,"Remove clip");actions.Children.Add(remove);
            foreach(Button b in actions.Children)b.Padding=new Thickness(3,1,3,1);
            var nodes=new StackPanel();
            foreach(var branch in ids.GroupBy(id=>groups[id])){
                var group=Tool(branch.Key.ToUpperInvariant(),()=>SelectGroup(branch.Key),"Select this branch");
                group.Foreground=gold;group.FontSize=12;group.HorizontalContentAlignment=HorizontalAlignment.Left;
                nodes.Children.Add(group);
                foreach(var id in branch){
                    var row=NamedRow(JointTitle(id),()=>Select(id,Keyboard.Modifiers));
                    row.MinHeight=22;row.Margin=new Thickness(7,1,2,1);
                    var parent=bones.Single(b=>b.Name==id).Parent;
                    row.ToolTip=(parent==null?"":JointTitle(parent)+"  →  ")+JointTitle(id);
                    joints[id]=row;nodes.Children.Add(row);
                }
            }
            var columns=new Grid();
            columns.RowDefinitions.Add(new(){Height=new GridLength(.41,GridUnitType.Star)});
            columns.RowDefinitions.Add(new(){Height=GridLength.Auto});
            columns.RowDefinitions.Add(new(){Height=new GridLength(.59,GridUnitType.Star)});
            columns.Children.Add(Scroll(library));
            Grid.SetRow(actions,1);columns.Children.Add(actions);
            var rigPanel=new DockPanel();
            filter=Tool("Solo",FilterTracks,"Show only selected tracks");
            DockAt(rigPanel,Row(Tool("All joints",()=>SelectGroup(null),"Ctrl+A"),filter),Dock.Top);
            rigPanel.Children.Add(Scroll(nodes));
            Grid.SetRow(rigPanel,2);columns.Children.Add(rigPanel);
            left.Children.Add(columns);
            return left;
        }

        StackPanel Inspector(){
            var panel=new StackPanel();
            var heading=new DockPanel();
            unlinked=Tool("",()=>{expanded=!expanded;TrackLinks();},"Show tracks for hidden or missing joints");
            AutomationProperties.SetName(unlinked,"Unlinked tracks");
            DockAt(heading,unlinked,Dock.Right);
            heading.Children.Add(Text("CLIP",13,gold,true));panel.Children.Add(heading);
            clipName=Input("Clip name",40,s=>{
                if(string.IsNullOrWhiteSpace(s) || s.Any(char.IsControl) ||
                    Doc.Clips.Any(c=>c!=Clip && c.Name.Equals(s,StringComparison.OrdinalIgnoreCase))){
                    host.Notice("Choose a unique clip name");return;
                }
                Change(Clip with{Name=s});Refresh(true);
            });
            panel.Children.Add(clipName);
            panel.Children.Add(detached);
            length=Input("Clip length in frames",3,s=>{
                if(!int.TryParse(s,out int n) || n<2 || n>AnimationClip.MaxFrames){host.Notice("Use 2 to 600 frames");return;}
                if(Clip.Tracks.Values.Any(row=>row[^1].Frame>n)){host.Notice("Move or remove later keys first");return;}
                Change(Clip with{Frames=n});Refresh(true);
            });
            rate=Input("Frames per second",2,s=>{
                if(!int.TryParse(s,out int n) || n<1 || n>60){host.Notice("Use 1 to 60 fps");return;}
                Change(Clip with{Fps=n});Refresh(true);
            });
            var timing=new DockPanel();
            DockAt(timing,Text("Frames",12,muted),Dock.Left);DockAt(timing,Text("fps",12,muted),Dock.Right);
            timing.Children.Add(Row(length,rate));panel.Children.Add(timing);
            panel.Children.Add(joint);panel.Children.Add(detail);
            AddAxis(panel,"Pitch",p=>p.Pitch,(p,v)=>p with{Pitch=v},180,"FF977A");
            AddAxis(panel,"Yaw",p=>p.Yaw,(p,v)=>p with{Yaw=v},180,"A4DA87");
            AddAxis(panel,"Roll",p=>p.Roll,(p,v)=>p with{Roll=v},180,"8ACBFF");
            offset.Children.Add(Text("HIP OFFSET",12,gold,true));
            AddAxis(offset,"X",p=>p.X,(p,v)=>p with{X=v},512,"FF977A");
            AddAxis(offset,"Y",p=>p.Y,(p,v)=>p with{Y=v},512,"A4DA87");
            AddAxis(offset,"Z",p=>p.Z,(p,v)=>p with{Z=v},512,"8ACBFF");
            panel.Children.Add(offset);
            panel.Children.Add(Text("TO NEXT KEY",12,gold,true));
            var curves=new UniformGrid{Columns=2};
            foreach(var e in Enum.GetValues<Interpolation>()){
                string title=e switch{Interpolation.EaseIn=>"Ease in",Interpolation.EaseOut=>"Ease out",_=>e.ToString()};
                var button=Tool(title,()=>Edit((_,p)=>p with{Ease=e}));
                curves.Children.Add(button);modes[e]=button;
            }
            curves.Children.Add(Tool("Reset pose",()=>Edit((_,p)=>new PoseKey(Frame,Ease:p.Ease)),"Key the rest pose on the selected joints"));
            panel.Children.Add(curves);
            return panel;
        }

        void AddAxis(StackPanel panel,string name,Func<PoseKey,float> read,Func<PoseKey,float,PoseKey> write,int limit,string tint){
            bool shift=panel==offset;
            var line=new DockPanel();
            var label=Text(name,13,Ink(tint));label.Width=32;DockAt(line,label,Dock.Left);
            void Apply(float value){
                if(updating)return;
                if(shift)Change(Clip.Edit(["anchor"],Frame,(id,_)=>write(Pose(id),value)));
                else Edit((_,p)=>write(p,value));
            }
            var field=Input(name,7,s=>{
                if(float.TryParse(s,out float n) && Math.Abs(n)<=limit)Apply(n);
                else host.Notice("Enter a value between "+(-limit)+" and "+limit);
            });
            field.Width=51;field.TextAlignment=TextAlignment.Right;DockAt(line,field,Dock.Right);
            var slider=new Slider{Minimum=-limit,Maximum=limit,TickFrequency=1,IsSnapToTickEnabled=true,
                VerticalAlignment=VerticalAlignment.Center,SmallChange=1,LargeChange=5,IsMoveToPointEnabled=true};
            AutomationProperties.SetName(slider,name);
            slider.PreviewMouseLeftButtonDown+=(_,_)=>{Pause();Doc.BeginDrag();};
            slider.LostMouseCapture+=(_,_)=>Doc.EndDrag();
            slider.AddHandler(Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler((_,_)=>Doc.EndDrag()),true);
            slider.ValueChanged+=(_,_)=>Apply((float)slider.Value);
            line.Children.Add(slider);panel.Children.Add(line);
            updates.Add(()=>{
                if(shift && !Selected.Contains("anchor"))return;
                float value=read(Pose(shift?"anchor":Current));
                slider.Value=value;
                bool mixed=!shift && Selected.Any(id=>Math.Abs(read(Pose(id))-value)>.01);
                field.Text=mixed?"Mixed":value.ToString("0.##",CultureInfo.CurrentCulture);
            });
        }

        DockPanel Transport(){
            var section=new DockPanel();
            var bar=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
            void Add(UIElement control)=>bar.Children.Add(control);
            Add(Symbol(jumpShape,"First frame","Home",()=>Seek(1)));
            Add(Symbol(stepShape,"Previous frame","Left",()=>Seek(Frame-1)));
            play=Symbol(playShape,"Play","Space",TogglePlay);play.Width=34;Add(play);
            Add(Symbol(stepShape,"Next frame","Right",()=>Seek(Frame+1),true));
            Add(Symbol(jumpShape,"Last frame","End",()=>Seek(Clip.Frames),true));
            Add(loop=Tool("Loop",()=>Change(Clip with{Loop=!Clip.Loop}),"Repeat playback"));
            currentFrame=Input("Go to frame",3,s=>{if(int.TryParse(s,out int f))Seek(f);});
            currentFrame.Width=42;currentFrame.TextAlignment=TextAlignment.Center;
            counter.MinWidth=68;Add(currentFrame);Add(counter);
            Add(Tool("+ Key",KeyPose,"Key selected joints"));
            Add(delete=Tool("Delete",DeleteKey,"Remove selected keys"));
            Add(Tool("Copy",CopyPose,"Copy selected pose  ·  Ctrl+C"));
            Add(paste=Tool("Paste",PastePose,"Paste at this frame  ·  Ctrl+V"));
            Add(Tool("Mirror",Mirror,"Key a mirrored pose on the opposite side"));
            timeline=new Timeline(this);
            Add(Tool("−",()=>timeline.Zoom(-1),"Zoom out"));
            Add(Tool("+",()=>timeline.Zoom(1),"Zoom in"));
            DockAt(section,bar,Dock.Top);section.Children.Add(timeline);
            return section;
        }

        void UpdateHeading(){
            heading.Text="ANIMATION MAKER"+(Doc.Dirty?"  *":"")+(heading.ActualWidth>=245?"   /   "+Clip.Name:"");
            heading.ToolTip=Clip.Name;
        }

        void Refresh(bool clipsChanged=false){
            Playing=false;time=Frame;
            UpdateHeading();
            visibleTracks.Clear();
            visibleTracks.AddRange(selectedOnly?ids.Where(Selected.Contains):ids);
            if(clipsChanged){
                if(backdrop==Clip || backdrop!=null && !Doc.Clips.Contains(backdrop))backdrop=null;
                library.Children.Clear();
                for(int i=0;i<Doc.Clips.Length;i++){
                    int index=i;var clip=Doc.Clips[i];
                    var button=NamedRow(clip.Name,()=>Switch(index));
                    button.ToolTip=clip.Name+"  ·  "+clip.Frames+" frames  ·  "+clip.Fps+" fps";
                    Light(button,i==Doc.Index);
                    var item=new DockPanel();
                    var layer=Tool("Base",()=>Layer(clip),"Preview "+clip.Name+" under the active clip");
                    layer.IsEnabled=i!=Doc.Index;
                    layer.Padding=new Thickness(3,1,3,1);Light(layer,clip==backdrop);
                    DockAt(item,layer,Dock.Right);item.Children.Add(button);
                    library.Children.Add(item);
                }
                remove.IsEnabled=Doc.Clips.Length>1;
                clipName.Text=Clip.Name;length.Text=Clip.Frames.ToString();rate.Text=Clip.Fps.ToString();
                ((DockPanel)library.Children[Doc.Index]).BringIntoView();
            }
            foreach(var (id,b) in joints)Light(b,Selected.Contains(id));
            TrackLinks();
            joint.Text=Selected.Count>1?Selected.Count+" joints":JointTitle(Current);
            joint.TextTrimming=TextTrimming.CharacterEllipsis;joint.ToolTip=joint.Text;
            offset.Visibility=Selected.Contains("anchor")?Visibility.Visible:Visibility.Collapsed;
            Light(loop,Clip.Loop);
            undo.IsEnabled=Doc.CanUndo;redo.IsEnabled=Doc.CanRedo;paste.IsEnabled=Doc.CanPaste;
            timeline.Refresh();UpdatePose();
        }

        void UpdatePose(){
            EndTest();
            wires.Shadows(onion && !Playing?Clip:null,Frame,backdrop);
            preview.Seek(Clip,time,backdrop);
            timeline.ShowTime();
            var glyph=(System.Windows.Shapes.Path)play.Content;
            var shape=Playing?pauseShape:playShape;
            if(glyph.Data!=shape){
                glyph.Data=shape;Light(play,Playing);
                Describe(play,Playing?"Pause":"Play","Space");
            }
            currentFrame.Text=Frame.ToString();
            counter.Text=$"/ {Clip.Frames}   {(Frame-1)/(double)Clip.Fps:0.00} s";
            int count=Selected.Count(id=>Clip.Has(id,Frame));
            delete.IsEnabled=count>0;
            detail.Text=count>0?$"{count} keyed  ·  Frame {Frame}":"Frame "+Frame+"  ·  Unkeyed";
            var rule=bones.First(b=>b.Name==Current).Rule;
            if(rule!=null && Selected.Count==1)detail.Text+="  ·  "+(rig.Drives.GetValueOrDefault(Current)?.Limit??rule.Limit)+"° limit";
            updating=true;
            foreach(var update in updates)update();
            updating=false;
            foreach(var (mode,b) in modes)Light(b,Selected.All(id=>Pose(id).Ease==mode));
        }
    }
}
