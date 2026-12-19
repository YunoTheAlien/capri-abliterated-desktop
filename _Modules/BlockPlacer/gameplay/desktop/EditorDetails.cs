using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    void BlueprintControls(StackPanel pane,Node point){
        var rule=point.Interaction!;
        AnimationClip[]? library=null;
        AnimationClip[] Choices()=>library??=draft.PointClips(point,ClipLibrary(draft.IsBlock));
        void Set(PointRule value){
            // The part may have been renamed since the controls were drawn.
            int i=draft.Nodes.FindIndex(n=>n.Id==point.Id);
            draft.Nodes[i]=draft.Nodes[i] with{Interaction=value};Rebuild();
        }
        pane.Children.Add(SectionBand("BLUEPRINT"));
        void Field(string name,string value,Action next){
            var line=TableLine(53,0);
            At(line,0,Text(name,13,muted));
            var choice=Small(value+"   ›",next);
            AutomationProperties.SetName(choice,name+", "+value);
            At(line,1,choice);pane.Children.Add(line);
        }
        Field("When",rule.Event switch{InputEvent.JumpHeld=>"Jump held",InputEvent.Falling=>"Falling",_=>"Interact"},
            ()=>Set(rule with{Event=(InputEvent)(((int)rule.Event+1)%Enum.GetValues<InputEvent>().Length)}));
        var actions=new WrapPanel();
        foreach(var a in Enum.GetValues<PartAction>()){
            string label=a switch{PartAction.PlayClip=>"Play clip",PartAction.Thrust=>"Thrust",_=>a.ToString()};
            actions.Children.Add(Small(label,()=>{
                var when=rule.Event;
                if(a==PartAction.Glide)when=InputEvent.Falling;
                if(a==PartAction.Thrust)when=InputEvent.JumpHeld;
                Set(rule with{Action=a,Event=when,Clip=a==PartAction.PlayClip?rule.Clip??Choices().FirstOrDefault()?.Name:null});
            },rule.Action==a));
        }
        pane.Children.Add(actions);
        if(rule.Action==PartAction.None)return;
        bool lift=rule.Action is PartAction.Glide or PartAction.Thrust;
        if(lift){
            pane.Children.Add(Counter("blocks/s",rule.Speed,1,12,n=>Set(rule with{Speed=n})));
            pane.Children.Add(Text(rule.Action==PartAction.Glide?"Descent limit":"Climb limit",12,muted));
        }
        if(rule.Action==PartAction.Thrust && point.Parent=="pack" && !draft.Nodes.Any(n=>n.Parent==point.Id)){
            var jets=Small("Add jets",()=>{draft.AddJets(point.Id);Rebuild();});
            jets.IsEnabled=draft.Nodes.Count<=30;
            jets.ToolTip="Add two editable nozzles";
            pane.Children.Add(jets);
        }
        var clips=rule.Action==PartAction.Grip?null:Choices();
        if(clips is {Length:>0}){
            var options=clips.Select(c=>(string?)c.Name).ToList();
            if(lift)options.Add(null);
            int index=options.IndexOf(rule.Clip);
            Field("Clip",index<0?"Missing":rule.Clip??"None",()=>Set(rule with{Clip=options[(index+1)%options.Count]}));
        }
        var preview=draft.Resolve(point,clips);
        if(preview==null && !lift){
            pane.Children.Add(Text(rule.Action==PartAction.Grip?"Add a split at this point":"Animate a joint on this branch",13,muted));
            return;
        }
        if(draft.IsBlock || rule.Event==InputEvent.Interact)
            pane.Children.Add(Text("Editor preview",12,muted));
        pane.Children.Add(Small("Test",()=>{
            if(lift){
                // Fit a short rise or descent in the viewport. World motion uses
                // the actual configured speed, collision and gravity.
                int end=12+48/rule.Speed;
                var tracks=preview==null?new Dictionary<string,PoseKey[]>():new(preview.Tracks);
                float height=.14f*Explorer.Units;
                tracks["anchor"]=rule.Action==PartAction.Glide
                    ?[new(1,Y:height,Ease:Interpolation.Linear),new(end)]
                    :[new(1),new(end,Y:height),new(end+9)];
                fitting!.Trigger(new AnimationClip(rule.Action.ToString(),end+9,24,false,tracks));
            }else fitting!.Trigger(preview!);
            Animate();
        },true));
    }

    static void PaintControls(StackPanel pane,BlockChange part,uint colour,Action<BlockChange> apply){
        pane.Children.Add(Text("COLOUR",12,muted,true));
        var palette=new UniformGrid{Columns=8};
        foreach(string hex in new[]{"623B28","A46B3E","DEA13F","E7D5A5","A54931","516B42","287D87","56E0EC",
                                   "221D22","485364","8997A3","E4EAF2","744A81","364477","9B674F","438878"}){
            var swatch=new Border{Height=18,Background=Ink(hex),Margin=new Thickness(2)};
            var button=Pick(swatch,()=>apply(part with{Tint=Convert.ToUInt32(hex,16)}),colour.ToString("X6")==hex);
            button.ToolTip="#"+hex;button.Padding=new Thickness(0);button.Margin=new Thickness(1);
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            AutomationProperties.SetName(button,"Colour #"+hex);
            palette.Children.Add(button);
        }
        pane.Children.Add(palette);
        var row=new DockPanel();
        var input=new TextBox{Text="#"+colour.ToString("X6"),MaxLength=7,Foreground=bright,CaretBrush=gold,
            Background=Ink("1B120B"),BorderBrush=rim,VerticalContentAlignment=VerticalAlignment.Center,
            Padding=new Thickness(4,1,4,1),Margin=new Thickness(2)};
        AutomationProperties.SetName(input,"Hex colour");
        void Paint(){
            string hex=input.Text.Trim().TrimStart('#');
            if(hex.Length==6 && uint.TryParse(hex,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out var tint))
                apply(part with{Tint=tint});
            else{input.BorderBrush=Ink("ED7D63");input.SelectAll();}
        }
        input.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;Paint();}};
        var reset=Small("Clear",()=>apply(part with{Tint=null}));
        DockPanel.SetDock(reset,Dock.Right);row.Children.Add(reset);
        var set=Small("Set",Paint);DockPanel.SetDock(set,Dock.Right);row.Children.Add(set);
        row.Children.Add(input);pane.Children.Add(row);
    }
}
