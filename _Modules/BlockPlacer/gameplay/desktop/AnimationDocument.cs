using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

internal sealed class AnimationDocument(AnimationClip[] clips)
{
    public const int MaxClips=64;
    public const int MaxKeys=24000;
    public const int MaxBytes=6*1024*1024;
    public AnimationClip[] Clips {get;private set;}=clips;
    AnimationClip[] saved=clips;
    public bool Dirty=>Clips!=saved;
    public void Saved()=>saved=Clips;
    public int Index {get;private set;}
    public AnimationClip Clip=>Clips[Index];
    public int Frame {get;private set;}=1;
    public bool CanUndo=>undo.Count>0;
    public bool CanRedo=>redo.Count>0;
    public bool CanPaste=>copied.Count>0;
    readonly record struct Revision(AnimationClip[] Clips,int Index,int Frame);
    readonly List<Revision> undo=[],redo=[];
    readonly Dictionary<string,PoseKey> copied=[];
    bool group,grouped;
    public void BeginDrag(){group=true;grouped=false;}
    public void EndDrag()=>group=grouped=false;

    public static bool Valid(AnimationClip[]? items)=>items is {Length:>0 and <=MaxClips} &&
        items.All(c=>c!=null && c.Valid()) &&
        items.Select(c=>c.Name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count()==items.Length &&
        Count(items)<=MaxKeys;
    static int Count(AnimationClip[] items)=>items.Sum(c=>c.Tracks.Values.Sum(row=>row.Length));

    public void Select(int index){Index=index;Seek(1);}
    public void Seek(int frame)=>Frame=Math.Clamp(frame,1,Clip.Frames);

    Revision Current=>new(Clips,Index,Frame);
    void Replace(AnimationClip[] items,int index){
        if(!group || !grouped){
            undo.Add(Current);
            if(undo.Count>80)undo.RemoveAt(0);
            grouped=group;
        }
        redo.Clear();Clips=items;Index=index;Seek(Frame);
    }
    public bool Change(AnimationClip clip){
        var next=(AnimationClip[])Clips.Clone();next[Index]=clip;
        if(Count(next)>MaxKeys || clip.Tracks.Count>128)return false;
        Replace(next,Index);return true;
    }
    public void History(bool forward){
        EndDrag();
        var from=forward?redo:undo;
        if(from.Count==0)return;
        (forward?undo:redo).Add(Current);
        var step=from[^1];from.RemoveAt(from.Count-1);
        Clips=step.Clips;Index=step.Index;Frame=step.Frame;
    }
    public bool New(bool copy){
        if(Clips.Length>=MaxClips)return false;
        string root=copy?Clip.Name[..Math.Min(30,Clip.Name.Length)]+" copy":"Clip";
        int n=1;
        while(Clips.Any(c=>c.Name.Equals(root+" "+n,StringComparison.OrdinalIgnoreCase)))n++;
        var clip=copy?Clip with{Name=root+" "+n}:new AnimationClip(root+" "+n,Clip.Frames,Clip.Fps,Clip.Loop,new());
        return Append(clip);
    }
    public bool Append(AnimationClip clip){
        if(Clips.Length>=MaxClips || !clip.Valid())return false;
        var name=clip.Name.Trim();
        string root=name[..Math.Min(name.Length,34)].TrimEnd();
        for(int n=2;Clips.Any(c=>c.Name.Trim().Equals(name,StringComparison.OrdinalIgnoreCase));n++)
            name=root+" "+n;
        AnimationClip[] next=[..Clips,clip with{Name=name}];
        if(Count(next)>MaxKeys)return false;
        Replace(next,next.Length-1);Seek(1);return true;
    }
    public bool Reconnect(string source,string target,IReadOnlySet<string> active){
        if(active.Contains(source) || !active.Contains(target) || Clip.Tracks.ContainsKey(target) ||
            !Clip.Tracks.TryGetValue(source,out var row))return false;
        var tracks=new Dictionary<string,PoseKey[]>(Clip.Tracks){[target]=row};
        tracks.Remove(source);
        var labels=Clip.TrackLabels?.Where(p=>p.Key!=source).ToDictionary();
        return Change(Clip with{Tracks=tracks,TrackLabels=labels});
    }
    public void Remove(){
        if(Clips.Length<2)return;
        Replace(Clips.Where((_,i)=>i!=Index).ToArray(),Math.Min(Index,Clips.Length-2));
        Seek(1);
    }
    public void Copy(IEnumerable<string> names,AnimationClip? backdrop){
        copied.Clear();
        foreach(var id in names)copied[id]=Clip.Evaluate(id,Frame,backdrop);
    }
    public AnimationClip Paste()=>Clip.Edit(copied.Keys,Frame,(id,_)=>copied[id]);
}
