using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    WearSettings draft=new();
    string selectedJoint="";
    bool blockMode,clampsOpen;
    int block;

    bool StoreSettings(WearSettings next)
    {
        if(!SaveLocal(SettingsFile,next))return false;
        if(next.Dye!=settings.Dye || next.Coat!=settings.Coat)RememberSkin(settings.Coat,settings.Dye);
        settings=next;
        figure=null;looks.Clear();
        return true;
    }

    static Button Small(string text,Action click,bool selected=false)
    {
        var button=Pick(text,click,selected);
        button.Padding=new Thickness(4,1,4,1);button.MinHeight=26;
        return button;
    }

    readonly HashSet<string> selection=[];
    static string BlockFileFor(bool neon)=>neon?"Neon.block.json":"Explorer.block.json";
    string BlockFile=>BlockFileFor(NeonSeat);
    (double Angle,bool Walking) beforeBlock;
    void EnterBlockEditor(){
        var stored=LoadLocal<WearSettings>(BlockFile);
        if(stored==null && System.IO.File.Exists(System.IO.Path.Combine(saveDirectory,BlockFile))){
            Notice("Could not open block. Your file has been kept.");return;
        }
        beforeBlock=(PlayerAngle,walking);PlayerAngle=30;walking=false;
        draft=WearSettings.Read(stored,true);
        BeginEdit("base",true);
    }
    void LeaveEditor(){
        if(draft.IsBlock)(PlayerAngle,walking)=beforeBlock;
        OpenPanel(draft.IsBlock?PanelId.Home:PanelId.Player);
    }
    void EnterEditor(string zone)
    {
        draft=settings.Copy();
        if(zone=="trail_pack")draft.PackRig=true;
        if(zone!="fox_ears" && Math.Cos(PlayerAngle*Math.PI/180)>.5)PlayerAngle=145;
        BeginEdit(zone=="trail_pack"?"pack":zone=="fox_tail"?settings.Tail switch{TailStyle.Bunny=>"bunny",TailStyle.Dragon=>"dragon1",_=>"tail1"}:"ear_left",false);
    }
    void BeginEdit(string id,bool shape){
        selectedJoint=id;
        selection.Clear();selection.Add(id);
        blockMode=shape;block=0;
        zoom=1;tilt=draft.IsBlock?19:6;pan=default;treePosition=0;
        OpenPanel(PanelId.Wear);
    }

    List<Explorer.Bone> editorBones=[];
    JointDrive Defaults(string name)=>JointDrive.From(editorBones.Single(b=>b.Name==name).Rule!);
    void Motion(StackPanel pane)
    {
        JointDrive Drive(string name)=>draft.Drives.GetValueOrDefault(name,Defaults(name));
        void Apply(Func<JointDrive,JointDrive> change,bool driversOnly=false){
            foreach(var name in selection){
                var before=Drive(name);
                if(driversOnly && before.Follow!=null)continue;
                var after=change(before).Bounded();
                draft.Drives[name]=draft.IsAnchor(name)?before with {X=after.X,Y=after.Y,Z=after.Z}:after;
            }
            fitting?.Wake();Animate();
        }
        void Adjust(string name,Func<JointDrive,float> get,int low,int high,Func<JointDrive,float,JointDrive> change,string unit="",bool driversOnly=false)
        {
            var line=new DockPanel{Height=33};
            var label=Text(name,13);label.Width=72;line.Children.Add(label);
            bool Editable(string n)=>!draft.IsAnchor(n) && (!driversOnly || Drive(n).Follow==null);
            float initial=get(Drive(selection.First(Editable)));
            bool mixed=selection.Any(n=>Editable(n) && Math.Abs(get(Drive(n))-initial)>.01f);
            string Value(double v)=>Math.Round(v)+unit;
            var value=Text(mixed?"Mixed":Value(initial),13,gold,true);value.Width=43;value.TextAlignment=TextAlignment.Right;
            DockPanel.SetDock(value,Dock.Right);line.Children.Add(value);
            var slider=new Slider{Minimum=low,Maximum=high,Value=initial,IsSnapToTickEnabled=true,
                TickFrequency=1,IsMoveToPointEnabled=true,VerticalAlignment=VerticalAlignment.Center,
                Foreground=gold,Background=rim};
            AutomationProperties.SetName(slider,name);
            slider.ValueChanged+=(_,_)=>{
                value.Text=Value(slider.Value);
                Apply(d=>change(d,(float)slider.Value),driversOnly);
            };
            line.Children.Add(slider);pane.Children.Add(line);
        }
        if(selection.Any(n=>!draft.IsAnchor(n))){
            var pair=selection.Count==2?editorBones.Where(b=>selection.Contains(b.Name)).Select(b=>b.Name).ToArray():[];
            if(pair.Length==2 && (draft.CanFollow(pair[1],pair[0]) || draft.CanFollow(pair[0],pair[1]))){
                // A fresh split is in tree order. When selecting manually,
                // the last picked joint follows the first. Keep an existing link.
                string follower=pair.FirstOrDefault(id=>Drive(id).Follow!=null)??selectedJoint;
                string source=pair.First(id=>id!=follower);
                if(!draft.CanFollow(follower,source))(source,follower)=(follower,source);
                pane.Children.Add(Text(Label(follower,draft)+"  ←  "+Label(source,draft),13,gold,true));
                var buttons=new UniformGrid{Columns=2};
                var current=Drive(follower);
                foreach(bool mirror in new[]{false,true}){
                    bool active=current.Follow==source && current.Mirror==mirror;
                    var link=Small(mirror?"Mirror":"Together",()=>{
                        if(active)draft.Unlink(follower);
                        else draft.Drives[follower]=Drive(follower) with{Follow=source,Mirror=mirror};
                        Rebuild();
                    },active);
                    link.ToolTip=active?"Unlink joints":mirror?"Reflect yaw and roll":"Match joint rotation";
                    buttons.Children.Add(link);
                }
                pane.Children.Add(buttons);
            }else if(selection.Count==1 && Drive(selectedJoint).Follow is {} leader){
                var link=Small((Drive(selectedJoint).Mirror?"Mirror: ":"Together: ")+Label(leader,draft)+"  ×",
                    ()=>{draft.Unlink(selectedJoint);Rebuild();},true);
                link.ToolTip="Unlink joints";pane.Children.Add(link);
            }
            bool linked=selection.All(n=>draft.IsAnchor(n) || Drive(n).Follow!=null);
            if(!linked){
                pane.Children.Add(Text("JOINT RESPONSE",13,gold,true));
                Adjust("Strength",d=>d.Strength*100,0,100,(d,v)=>d with {Strength=v/100},"%",driversOnly:true);
            }
            Adjust("Swing limit",d=>d.Limit,0,60,(d,v)=>d with {Limit=v},"°");
            if(!linked){
                Adjust("Pendulum",d=>d.Weight*100,0,100,(d,v)=>d with {Weight=v/100},"%",driversOnly:true);
                Adjust("Swish",d=>d.Wave,0,40,(d,v)=>d with {Wave=v},"°",driversOnly:true);
                pane.Children.Add(Text("ROTATION",13,gold,true));
                Adjust("Pitch",d=>d.Pitch,-60,60,(d,v)=>d with {Pitch=v},"°",driversOnly:true);
                Adjust("Yaw",d=>d.Yaw,-60,60,(d,v)=>d with {Yaw=v},"°",driversOnly:true);
                Adjust("Roll",d=>d.Roll,-60,60,(d,v)=>d with {Roll=v},"°",driversOnly:true);
            }
            var toggle=Small("Clamps  ›",()=>{clampsOpen=!clampsOpen;Rebuild();},clampsOpen);
            pane.Children.Add(toggle);
            if(clampsOpen){
                Adjust("Pitch ±",d=>d.PitchMax,0,60,(d,v)=>d with{PitchMax=v},"°");
                Adjust("Yaw ±",d=>d.YawMax,0,60,(d,v)=>d with{YawMax=v},"°");
                Adjust("Roll ±",d=>d.RollMax,0,60,(d,v)=>d with{RollMax=v},"°");
                Adjust("Speed",d=>d.Speed,0,360,(d,v)=>d with{Speed=v},"°/s");
            }
        }
        pane.Children.Add(Text(draft.IsAnchor(selectedJoint)?"ANCHOR OFFSET":"JOINT OFFSET",13,gold,true));
        var mounts=new UniformGrid{Columns=3};
        foreach(string axis in new[]{"X","Y","Z"}){
            var drive=Drive(selectedJoint);
            int n=(int)(axis=="X"?drive.X:axis=="Y"?drive.Y:drive.Z);
            mounts.Children.Add(Counter(axis,n,-12,12,v=>{
                Apply(d=>axis=="X"?d with {X=d.X+v-n}:axis=="Y"?d with {Y=d.Y+v-n}:d with {Z=d.Z+v-n});
                Rebuild();
            }));
        }
        pane.Children.Add(mounts);
    }

    static DockPanel Counter(string axis,int n,int min,int max,Action<int> set,int step=1)
    {
        var line=new DockPanel();
        void Add(string label,Dock side,int next){
            var button=Small(label,()=>set(next));
            button.Width=23;button.Margin=new Thickness(1,3,1,3);
            button.IsEnabled=next>=min && next<=max;
            AutomationProperties.SetName(button,axis+" "+label);
            DockPanel.SetDock(button,side);line.Children.Add(button);
        }
        Add("−",Dock.Left,n-step);Add("+",Dock.Right,n+step);
        var text=Text(axis+" "+n,12,bright,true);text.TextAlignment=TextAlignment.Center;text.Margin=new Thickness(0);
        line.Children.Add(text);
        return line;
    }

    void Shape(StackPanel pane,Explorer.Box[] group)
    {
        if(!draft.Blocks.TryGetValue(selectedJoint,out var changes))
            draft.Blocks[selectedJoint]=changes=Enumerable.Range(0,group.Length).Select(i=>new BlockChange(i)).ToList();
        var part=changes[block];
        var shape=group[block];
        var row=new DockPanel();
        var remove=Small("Remove",()=>{changes.RemoveAt(block);block=Math.Min(block,changes.Count-1);Rebuild();});
        remove.IsEnabled=changes.Count>1;DockPanel.SetDock(remove,Dock.Right);row.Children.Add(remove);
        var add=Small("Copy",()=>{
            changes.Add(part with {X=part.X>48?part.X-8:part.X+8});block=changes.Count-1;Rebuild();
        });
        add.IsEnabled=changes.Count<16;DockPanel.SetDock(add,Dock.Right);row.Children.Add(add);
        var previous=Small("‹",()=>{block=(block+changes.Count-1)%changes.Count;Rebuild();});
        row.Children.Add(previous);
        var next=Small("›",()=>{block=(block+1)%changes.Count;Rebuild();});
        DockPanel.SetDock(next,Dock.Right);row.Children.Add(next);
        row.Children.Add(Text("Block "+(block+1)+" / "+group.Length,13,gold,true));
        pane.Children.Add(row);
        void Set(BlockChange value){changes[block]=value;Rebuild();}
        var shapes=new UniformGrid{Columns=4};
        foreach(var style in Enum.GetValues<BlockShape>()){
            var button=Small(style==BlockShape.Chamfer?"Bevel":style.ToString(),()=>Set(part with {Shape=style}),part.Shape==style);
            button.ToolTip=style==BlockShape.Chamfer?"Chamfered edges":style.ToString();
            shapes.Children.Add(button);
        }
        pane.Children.Add(shapes);
        PaintControls(pane,part,shape.Colour,Set);
        pane.Children.Add(Text("POSITION",12,muted,true));
        var pos=new UniformGrid{Columns=3};
        pos.Children.Add(Counter("X",part.X,-64,64,n=>Set(part with {X=n})));
        pos.Children.Add(Counter("Y",part.Y,-64,64,n=>Set(part with {Y=n})));
        pos.Children.Add(Counter("Z",part.Z,-64,64,n=>Set(part with {Z=n})));
        pane.Children.Add(pos);
        pane.Children.Add(Text("SIZE",12,muted,true));
        var size=new UniformGrid{Columns=3};
        int max=draft.IsBlock?64:92,units=draft.IsBlock?32:(int)Explorer.Units;
        int w=(int)Math.Round(shape.Size.X*units),h=(int)Math.Round(shape.Size.Y*units),
            d=(int)Math.Round(shape.Size.Z*units);
        size.Children.Add(Counter("W",w,1,Math.Min(max,w-part.Width+64),n=>Set(part with {Width=part.Width+n-w})));
        size.Children.Add(Counter("H",h,1,Math.Min(max,h-part.Height+64),n=>Set(part with {Height=part.Height+n-h})));
        size.Children.Add(Counter("D",d,1,Math.Min(max,d-part.Depth+64),n=>Set(part with {Depth=part.Depth+n-d})));
        pane.Children.Add(size);
        pane.Children.Add(Counter("Turn",part.Turn,-180,180,n=>Set(part with {Turn=n}),5));
        pane.Children.Add(SectionPreview(ExplorerModel.Make([shape]),88,64));
    }

    internal static Viewport3D SectionPreview(System.Windows.Media.Media3D.GeometryModel3D model,double width,double height){
        var chip=Showcase(model,width,height,25,item:true);
        var camera=(System.Windows.Media.Media3D.OrthographicCamera)chip.Camera;
        var box=model.Bounds;
        double x=box.SizeX,y=box.SizeY,z=box.SizeZ;
        camera.Width=1.08*Math.Sqrt(x*x+y*y+z*z)*Math.Max(1,width/height);
        return chip;
    }
}
