using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal Studio? studio;
    string ClipFile(bool worldBlock)=> (NeonSeat?"Neon":"Explorer")+(worldBlock?".block":"")+".animations.json";
    AnimationClip[]? ClipLibrary(bool worldBlock){
        string file=ClipFile(worldBlock);
        var clips=LoadLocal<AnimationClip[]>(file);
        if(clips==null && !File.Exists(Path.Combine(saveDirectory,file)))
            clips=worldBlock?[new("Turn",36,24,false,new(){["base"]=[new(1),new(18,Yaw:40),new(36)]})]:AnimationClip.Defaults();
        return AnimationDocument.Valid(clips)?clips:null;
    }

    void StartStudio(bool fromEditor)
    {
        var clips=ClipLibrary(fromEditor && draft.IsBlock);
        if(!AnimationDocument.Valid(clips)){Notice("Could not read animations. Your file has been kept.");return;}
        Appearance();
        studio=new Studio(this,fromEditor,new AnimationDocument(clips!));
        OpenPanel(PanelId.Maker);
    }

    internal sealed partial class Studio
    {
        readonly WorkshopWindow host;
        readonly bool fromEditor;
        readonly WearSettings rig;
        readonly List<Explorer.Bone> bones;
        readonly List<string> ids=[];
        readonly List<string> visibleTracks=[];
        bool selectedOnly;
        readonly Dictionary<string,string> groups=[];
        readonly (double Angle,double Tilt,double Zoom,Vector Pan) previous;
        internal readonly AnimationDocument Doc;
        internal readonly HashSet<string> Selected=[];
        internal string Current {get;private set;}
        internal bool Playing {get;private set;}
        double time=1;
        Fitting preview=null!;
        Links wires=null!;
        internal readonly Grid View=new();
        AnimationClip Clip=>Doc.Clip;
        AnimationClip? backdrop;
        bool onion;
        PoseKey Pose(string id)=>Clip.Evaluate(id,Frame,backdrop);
        void Layer(AnimationClip clip){
            backdrop=backdrop==clip?null:clip;
            Refresh(true);
        }
        int Frame=>Doc.Frame;
        public Studio(WorkshopWindow window,bool editing,AnimationDocument doc)
        {
            host=window;fromEditor=editing;Doc=doc;
            previous=(host.PlayerAngle,host.tilt,host.zoom,host.pan);
            if(!editing){host.PlayerAngle=24;host.tilt=5;host.zoom=1;host.pan=default;}
            rig=editing?host.draft:host.settings.Copy();
            bones=rig.Bones(host.Invisible());
            foreach(var b in bones){
                // A rigid socket still passes its branch on to its children.
                if(!rig.IsAnchor(b.Name))ids.Add(b.Name);
                groups[b.Name]=rig.IsBlock?"Block":b.Name switch{
                    "pack"=>"Backpack",
                    "leftShoulder" or "leftElbow"=>"Left arm","rightShoulder" or "rightElbow"=>"Right arm",
                    "leftHip" or "leftKnee"=>"Left leg","rightHip" or "rightKnee"=>"Right leg",
                    _ when b.Rule==null=>"Body",
                    _ when b.Name.StartsWith("ear_")=>"Ears",
                    _ when b.Parent=="anchor"=>"Tail",
                    _=>groups.GetValueOrDefault(b.Parent!)??"Attachments"};
            }
            if(editing)Selected.UnionWith(host.selection.Where(ids.Contains));
            if(Selected.Count==0)Selected.Add(rig.IsBlock?"base":"spine");
            Current=Selected.Contains(host.selectedJoint)?host.selectedJoint:Selected.First();
            // Keep each branch together. Bring the draft's active branch to
            // the top of both lists before the first layout pass.
            if(editing)ids=ids.OrderBy(id=>groups[id]==groups[Current]?0:1).ToList();
        }

        // Body links describe the visible direction only. The solver still uses
        // the unmodified rig and the authored reach of every secondary joint.
        static Explorer.Bone Direction(Explorer.Bone bone){
            if(bone.Rule!=null)return bone;
            float length=bone.Name switch{
                "anchor"=>-34,"lowerTorso"=>45,"spine"=>78,"neck"=>83,
                "leftHip" or "rightHip"=>-82,"leftKnee" or "rightKnee"=>-99,
                "leftShoulder" or "rightShoulder"=>-56,_=>-83};
            return bone with{Rule=new(bone.Name,new(0,length/Explorer.Units,0),0,0)};
        }
        internal bool Testing {get;private set;}
        internal bool Active=>Testing?preview.Active(false):Playing;
        internal Action? TestChanged;
        internal void ToggleTest(){
            if(Testing){Seek(Frame);return;}
            Pause();
            Testing=true;
            play.ToolTip="Stop movement preview and play";
            System.Windows.Automation.AutomationProperties.SetName(play,"Play");
            wires.Shadows(null,Frame,backdrop);
            preview.StartTest(host.PlayerAngle,Clip,Frame,backdrop);
            TestChanged?.Invoke();
            host.Animate();
        }
        void EndTest(){
            if(!Testing)return;
            Testing=false;
            Describe(play,"Play","Space");
            host.previewHeld.Clear();
            preview.Input=default;
            TestChanged?.Invoke();
        }

        internal bool Onion=>onion;
        internal void ToggleOnion(){
            onion=!onion;UpdatePose();
        }

        internal void Attach(Fitting fit,Links links){preview=fit;wires=links;}
        internal void Show(){
            if(View.Children.Count==0){
                var stage=host.RigStage(rig,rig.Parts(host.Invisible()),bones,bones.Select(Direction).ToList(),this);
                Build(stage);
                Refresh(true);
            }
            host.fitting=preview;
            if(View.Parent is Grid old)old.Children.Remove(View);
            host.overlay.Child=host.Floating(View,"Animation");
        }

        internal void Select(string id,ModifierKeys keys){
            if(!ids.Contains(id))return;
            Pause();
            if(keys.HasFlag(ModifierKeys.Shift)){
                int a=ids.IndexOf(Current),b=ids.IndexOf(id);
                if(!keys.HasFlag(ModifierKeys.Control))Selected.Clear();
                Selected.UnionWith(ids.GetRange(Math.Min(a,b),Math.Abs(a-b)+1));
            }else if(keys.HasFlag(ModifierKeys.Control)){
                if(Selected.Contains(id) && Selected.Count>1){Selected.Remove(id);id=Selected.First();}
                else Selected.Add(id);
            }else{Selected.Clear();Selected.Add(id);}
            Current=id;Refresh();Follow();
        }
        void SelectGroup(string? group){
            Pause();Selected.Clear();Selected.UnionWith(ids.Where(id=>group==null || groups[id]==group));
            Current=Selected.First();Refresh();Follow();
        }
        void FilterTracks(){
            selectedOnly=!selectedOnly;
            Light(filter,selectedOnly);
            Refresh();Follow();
        }
        void Follow(){
            joints[Current].BringIntoView();
            timeline.Reveal(Current);
        }
        internal Action<Point>? BeginTurn(Point start,System.Numerics.Vector3 eye){
            if(Testing || wires.Visibility!=Visibility.Visible || wires.At(start) is not string id || !ids.Contains(id))return null;
            var segment=wires.Projected.ToArray().First(s=>s.Name==id);
            if(!Selected.Contains(id))Select(id,ModifierKeys.None);
            Pause();
            var source=Clip;
            var axes=bones.Where(b=>Selected.Contains(b.Name)).ToDictionary(b=>b.Name,b=>preview.Motion.LocalAxis(b,eye));
            var origin=start-segment.Pivot;
            Doc.BeginDrag();
            return point=>{
                var target=point-segment.Pivot;
                double angle=origin.Length<4?(start.X-point.X)*.012:-Vector.AngleBetween(origin,target)*Math.PI/180;
                if(!double.IsFinite(angle) || target.Length<1)return;
                Change(source.Edit(axes.Keys,Frame,(name,_)=>
                    source.Evaluate(name,Frame,backdrop).Turn(axes[name],(float)angle)));
            };
        }
        internal void Seek(int frame){
            Playing=false;Doc.Seek(frame);time=Frame;UpdatePose();
        }
        internal void Pause(){
            if(Playing || Testing)Seek(Frame);
        }
        void TogglePlay(){
            if(Playing){Pause();return;}
            if(!Clip.Loop && Frame==Clip.Frames)Seek(1);
            Playing=true;time=Frame;UpdatePose();host.Animate();
        }
        internal void Advance(int ms){
            if(Testing){preview.Advance(ms,host.PlayerAngle,false);return;}
            if(!Playing)return;
            time+=ms*Clip.Fps/1000.0;
            if(!Clip.Loop && time>=Clip.Frames){Seek(Clip.Frames);return;}
            if(time>=Clip.Frames+1)time=1+(time-1)%Clip.Frames;
            // Only the matrices need subframe updates. Keep text and input
            // changes at the clip rate while the viewport moves smoothly.
            if((int)time==Frame){preview.Seek(Clip,time,backdrop);return;}
            Doc.Seek((int)time);
            UpdatePose();
        }
        internal void MoveKeys(int from,int to){
            if(from==to)return;
            var next=Clip.Move(Selected,from,to);
            if(next==null){host.Notice("A key already occupies that frame");Seek(from);return;}
            Doc.Seek(from);Change(next);Seek(to);
        }
        void Change(AnimationClip clip){
            Playing=false;
            if(!Doc.Change(clip))host.Notice("Animation library is full");
            Refresh();
        }
        void Edit(Func<string,PoseKey,PoseKey?> apply){
            Change(Clip.Edit(Selected,Frame,(id,_)=>apply(id,Pose(id))));
        }
        void KeyPose()=>Edit((_,pose)=>pose);
        void DeleteKey(){
            if(Selected.Any(id=>Clip.Has(id,Frame)))Edit((_,_)=>null);
        }
        void CopyPose(){Doc.Copy(Selected,backdrop);paste.IsEnabled=true;host.Notice("Pose copied");}
        void PastePose(){if(Doc.CanPaste)Change(Doc.Paste());}
        void Mirror(){
            var names=Selected.Select(AnimationClip.Opposite).Where(ids.Contains).ToList();
            Change(Clip.Edit(names,Frame,(id,_)=>Pose(AnimationClip.Opposite(id)).Mirror()));
            Selected.Clear();Selected.UnionWith(names);Current=names.First();Refresh();Follow();
        }
        void Switch(int i){Doc.Select(i);Refresh(true);}
        void AddClip(bool copy){
            if(!Doc.New(copy)){host.Notice("Animation library is full");return;}
            Refresh(true);clipName.Focus();clipName.SelectAll();
        }
        void RemoveClip(){
            if(Doc.Clips.Length<=1)return;
            Pause();
            if(MessageBox.Show(host,"Remove “"+Clip.Name+"” from this library?","Animation Maker",
                MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            Doc.Remove();Refresh(true);
        }
        void History(bool forward){Doc.History(forward);Refresh(true);}

        internal bool Save(){
            var clips=Doc.Clips.Select(c=>ClipFileData.WithNames(c,rig)).ToArray();
            if(!AnimationDocument.Valid(clips) ||
                System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(clips).Length>AnimationDocument.MaxBytes){
                host.Notice("Unable to save this animation library");return false;
            }
            if(!host.SaveLocal(host.ClipFile(rig.IsBlock),clips))return false;
            Doc.Saved();Refresh();host.Notice("Animations saved");return true;
        }
        internal bool CanLeave(){
            Pause();
            if(!Doc.Dirty)return true;
            var choice=MessageBox.Show(host,"Save changes to your animations?","Animation Maker",
                MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.Cancel);
            return choice==MessageBoxResult.No || choice==MessageBoxResult.Yes && Save();
        }
        void Close(){
            if(!CanLeave())return;
            (host.PlayerAngle,host.tilt,host.zoom,host.pan)=previous;
            host.studio=null;
            host.OpenPanel(fromEditor?PanelId.Wear:PanelId.Home);
        }

        internal bool Handle(Key code,bool repeat,ModifierKeys modifiers){
            if(code is Key.Left or Key.Right){Seek(Frame+(code==Key.Left?-1:1));return true;}
            if(repeat)return false;
            if(modifiers==ModifierKeys.Control){
                switch(code){
                    case Key.Z:History(false);break;
                    case Key.Y:History(true);break;
                    case Key.C:CopyPose();break;
                    case Key.V:PastePose();break;
                    case Key.S:Save();break;
                    case Key.A:SelectGroup(null);break;
                    default:return false;
                }
            }else switch(code){
                case Key.Escape:if(Testing)Pause();else Close();break;
                case Key.Space:if(!Testing)TogglePlay();break;
                case Key.Delete:DeleteKey();break;
                case Key.Home:Seek(1);break;
                case Key.End:Seek(Clip.Frames);break;
                default:return false;
            }
            return true;
        }
    }
}
