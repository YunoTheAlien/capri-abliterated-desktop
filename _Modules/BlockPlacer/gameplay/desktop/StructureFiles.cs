using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    const string printExtension=".bpstructure";
    sealed record SavedStructure(int Version,StructurePrint Plan);
    static readonly JsonSerializerOptions printOptions=new(){
        MaxDepth=6,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        Converters={new JsonStringEnumConverter<Tile>(allowIntegerValues:false)}
    };

    void ChoosePrint(StructurePrint? source=null){
        FileDialog dialog=source==null?
            new OpenFileDialog{Title="Import structure",CheckFileExists=true}:
            new SaveFileDialog{Title="Export structure",OverwritePrompt=true,
                FileName=string.Concat(source.Name.Split(Path.GetInvalidFileNameChars())).TrimEnd(' ','.')};
        dialog.RestoreDirectory=true;dialog.DefaultExt=printExtension;
        dialog.Filter="BlockPlacer structure (*.bpstructure)|*.bpstructure";
        if(dialog.ShowDialog(this)!=true)return;
        if(source==null)ImportPrint(dialog.FileName);else ExportPrint(dialog.FileName,source);
    }
    internal bool ImportPrint(string path){
        try{
            if(!Path.GetExtension(path).Equals(printExtension,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
            using var input=File.OpenRead(path);
            if(input.Length>196608)throw new InvalidDataException();
            var data=new byte[(int)input.Length];input.ReadExactly(data);
            if(JsonSerializer.Deserialize<SavedStructure>(data,printOptions) is not {Version:1,Plan:{} plan} || !plan.Valid())
                throw new InvalidDataException();
            noticePanel.Visibility=System.Windows.Visibility.Collapsed;
            draftPrint=originalPrint=plan;PrintEditor();return true;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException){
            Notice("Choose a valid BlockPlacer .bpstructure file");return false;
        }
    }
    internal bool ExportPrint(string path,StructurePrint print){
        if(!Path.GetExtension(path).Equals(printExtension,StringComparison.OrdinalIgnoreCase) ||
            !Walker.Prints.Contains(print) || !print.Valid())return false;
        try{
            var data=JsonSerializer.SerializeToUtf8Bytes(new SavedStructure(1,print),printOptions);
            var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))output.Write(data);
            File.Move(temp,path,true);
            Notice("Exported "+print.Name);return true;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){
            Notice("Could not export this structure");return false;
        }
    }
}
