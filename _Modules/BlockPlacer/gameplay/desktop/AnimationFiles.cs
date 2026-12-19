using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal sealed partial class Studio
    {
        const string fileFilter="BlockPlacer animation (*.bpclip)|*.bpclip";
        static readonly Geometry takeShape=Geometry.Parse("M1,13 H3 V17 H17 V13 H19 V19 H1 Z M8,1 H12 V8 H17 L10,15 3,8 H8 Z"),
            sendShape=Geometry.Parse("M1,13 H3 V17 H17 V13 H19 V19 H1 Z M8,15 H12 V8 H17 L10,1 3,8 H8 Z");

        void ChooseFile(bool save){
            Pause();
            FileDialog dialog=save?
                new SaveFileDialog{Title="Export clip",OverwritePrompt=true,
                    FileName=string.Concat(Clip.Name.Split(Path.GetInvalidFileNameChars())).TrimEnd(' ','.')}:
                new OpenFileDialog{Title="Import clip",CheckFileExists=true};
            dialog.DefaultExt=".bpclip";dialog.Filter=fileFilter;
            dialog.RestoreDirectory=true;
            var samples=Path.Combine(AppContext.BaseDirectory,"samples");
            if(!save && Directory.Exists(samples))dialog.InitialDirectory=samples;
            if(dialog.ShowDialog(host)!=true)return;
            if(save)ExportFile(dialog.FileName);else ImportFile(dialog.FileName);
        }

        internal bool ImportFile(string path){
            try{
                using var input=File.OpenRead(path);
                if(input.Length>AnimationDocument.MaxBytes)throw new InvalidDataException("Clip is too large");
                var data=new byte[(int)input.Length];input.ReadExactly(data);
                var clip=ClipFileData.Decode(data,rig.IsBlock);
                if(!Doc.Append(clip)){host.Notice("Animation library is full");return false;}
                Refresh(true);host.Notice("Imported "+Clip.Name);return true;
            }catch(Exception e) when(e is JsonException or InvalidDataException or IOException or UnauthorizedAccessException){
                host.Notice(rig.IsBlock?"Choose a block .bpclip file.":"Choose an Explorer .bpclip file.");return false;
            }
        }

        internal bool ExportFile(string path){
            if(!Path.GetExtension(path).Equals(".bpclip",StringComparison.OrdinalIgnoreCase)){
                host.Notice("Use the .bpclip extension");return false;
            }
            var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                var bytes=ClipFileData.Encode(Clip,rig);
                using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))output.Write(bytes);
                File.Move(temp,path,true);
                host.Notice("Exported "+Clip.Name);return true;
            }catch(Exception e) when(e is InvalidDataException or IOException or UnauthorizedAccessException){
                try{File.Delete(temp);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
                host.Notice("Could not export this clip");return false;
            }
        }

        readonly StackPanel detached=new();
        Button unlinked=null!;
        bool expanded;
        void TrackLinks(){
            detached.Children.Clear();
            var missing=Clip.Tracks.Keys.Where(id=>!joints.ContainsKey(id)).ToArray();
            unlinked.Visibility=missing.Length==0?Visibility.Collapsed:Visibility.Visible;
            if(missing.Length==0){expanded=false;return;}
            unlinked.Content="Unlinked ("+missing.Length+")";Light(unlinked,expanded);
            if(!expanded)return;
            bool free=Selected.Count==1 && !Clip.Tracks.ContainsKey(Current);
            var title=Text(free?"Move to "+JointTitle(Current):"Select one empty joint",13,gold,true);
            title.TextWrapping=TextWrapping.Wrap;detached.Children.Add(title);
            foreach(var source in missing){
                var label=Clip.TrackLabels?.GetValueOrDefault(source)??source switch{
                    _ when source.StartsWith("dragon")=>"Dragon "+Label(source,rig),
                    _ when source.StartsWith("tail")=>"Fox "+Label(source,rig),
                    _ when Guid.TryParseExact(source,"N",out _)=>rig.NameOf(source)==source?"Custom joint":rig.NameOf(source),
                    _=>JointTitle(source)};
                int count=Clip.Tracks[source].Length;
                var button=Tool("",()=>{
                    Pause();
                    if(Selected.Count==1 && Doc.Reconnect(source,Current,joints.Keys.ToHashSet())){
                        Refresh();Follow();
                    }
                });
                var line=new DockPanel();
                DockAt(line,Text("Link",12,gold,true),Dock.Right);
                string prefix=label==JointTitle(Current)?"Old ":"";
                line.Children.Add(new TextBlock{Text=prefix+label+"  ·  "+count+(count==1?" key":" keys"),
                    TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center});
                button.Content=line;
                button.Padding=new Thickness(5,0,1,0);
                AutomationProperties.SetName(button,"Link "+label);
                var row=Clip.Tracks[source];
                button.ToolTip=(free?"Move "+label+" to "+JointTitle(Current):"Choose a joint with no keys")+
                    "\n"+label+"  ·  "+(count==1?"Frame "+row[0].Frame:"Frames "+row[0].Frame+"–"+row[^1].Frame);
                ToolTipService.SetShowOnDisabled(button,true);
                button.IsEnabled=free;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                detached.Children.Add(button);
            }
        }
    }
}
