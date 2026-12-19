using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

// Single-clip exchange stays separate from the seat's working library.
internal sealed record ClipFileData(string Format,int Version,string Rig,AnimationClip Clip)
{
    const string format="BlockPlacer.Animation";
    static string RigType(bool block)=>block?"Block":"Explorer";
    const int version=1;
    static readonly JsonSerializerOptions options=new(){
        UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties=false,RespectRequiredConstructorParameters=true
    };

    public static AnimationClip WithNames(AnimationClip clip,WearSettings rig){
        var labels=clip.TrackLabels==null?new Dictionary<string,string>():new(clip.TrackLabels);
        foreach(var node in rig.Nodes)
            if(clip.Tracks.ContainsKey(node.Id))labels[node.Id]=node.Title??node.Id;
        return clip with{TrackLabels=labels.Count==0?null:labels};
    }

    public static byte[] Encode(AnimationClip clip,WearSettings rig){
        var entry=WithNames(clip,rig);
        if(!AnimationDocument.Valid([entry]))throw new InvalidDataException("Invalid animation");
        var data=JsonSerializer.SerializeToUtf8Bytes(new ClipFileData(format,version,RigType(rig.IsBlock),entry),options);
        if(data.Length>AnimationDocument.MaxBytes)throw new InvalidDataException("Clip is too large");
        return data;
    }

    public static AnimationClip Decode(ReadOnlySpan<byte> data,bool worldBlock=false){
        if(data.Length>AnimationDocument.MaxBytes)throw new InvalidDataException("Clip is too large");
        var file=JsonSerializer.Deserialize<ClipFileData>(data,options);
        if(file is not {Format:format,Version:version} || file.Rig!=RigType(worldBlock) || !AnimationDocument.Valid([file.Clip]))
            throw new InvalidDataException("Unsupported clip or rig");
        var clip=file.Clip;
        // A number on another pre-ID rig can refer to an entirely different
        // part. Require an explicit match for these imported rows only.
        foreach(var name in clip.Tracks.Keys.Where(k=>k.StartsWith("Joint ",StringComparison.Ordinal)).ToArray()){
            var id=Node.NewId();
            var row=clip.Tracks[name];
            clip.Tracks.Remove(name);
            clip.Tracks.Add(id,row);
            var labels=clip.TrackLabels??new();
            labels[id]=labels.Remove(name,out var saved)?saved:name;
            clip=clip with{TrackLabels=labels};
        }
        return clip;
    }
}
