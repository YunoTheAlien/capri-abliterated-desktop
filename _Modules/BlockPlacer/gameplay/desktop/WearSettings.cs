using System.Numerics;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

// Stock cuboids keep their order. A local edit stores only the source index and
// offsets, so a second copy can still follow a later change to the source part.
internal sealed record BlockChange(int Source,int X=0,int Y=0,int Z=0,int Width=0,int Height=0,int Depth=0,int Turn=0,BlockShape Shape=BlockShape.Box,uint? Tint=null)
{
    public Explorer.Box Apply(Explorer.Box box,bool worldBlock)
    {
        float units=worldBlock?32:Explorer.Units;
        var size=box.Size+new Vector3(Width,Height,Depth)/units;
        var pose=Matrix4x4.CreateRotationZ(Turn*MathF.PI/180)*box.Pose;
        pose.Translation+=new Vector3(X,Y,Z)/units;
        return box with {Size=Vector3.Clamp(size,new Vector3(1/units),new Vector3(worldBlock?2:.36f)),Pose=pose,Shape=Shape,Colour=Tint??box.Colour};
    }
}

internal sealed record Node(string Id,string Parent,bool Anchor,string? Title=null,PointRule? Interaction=null,int Side=0)
{
    // Older saved rigs used the displayed number as their ID. Keep the original
    // key for their parent links, geometry, drives and already authored clips.
    public const int MaxTitle=22;
    public static string NewId()=>Guid.NewGuid().ToString("N");
    public static bool ValidTitle(string? title)=>!string.IsNullOrWhiteSpace(title) &&
        title.Length<=MaxTitle && !title.Any(char.IsControl);
    public bool Valid(){
        if(Side is < -1 or > 1 || Title!=null && !ValidTitle(Title))return false;
        if(Interaction!=null && (!Anchor || !Interaction.Valid()))return false;
        if(Id is {Length:32} && Guid.TryParseExact(Id,"N",out _))return Title!=null;
        return Id is {Length:>0 and <=24} && !Id.Any(char.IsControl) &&
            Id.StartsWith(Anchor?"Anchor ":"Joint ",StringComparison.Ordinal);
    }
}

internal sealed partial class WearSettings
{
    // The caller owns the document type. A loaded file cannot switch save targets.
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsBlock {get;private init;}
    public bool PackRig {get;set;}
    public bool Mechanical(string id)=>IsBlock || RootOf(id)=="pack";
    public string RootOf(string id){
        while(Nodes.Find(n=>n.Id==id) is {} node)id=node.Parent;
        return id;
    }
    static readonly Vector3 blockCentre=new(0,.865f,0);
    static readonly Vector3 packCentre=new(0,264/Explorer.Units,-65/Explorer.Units);
    public TailStyle Tail {get;set;}
    public int Coat {get;set;}
    public int Dye {get;set;}
    public List<Node> Nodes {get;set;}=[];

    // Additional joints grow out of the chosen tip. An anchor adds no geometry
    // and remains rigid. Offsets in Drives relocate the entire attached branch.
    public List<Explorer.Bone> Bones(IReadOnlySet<string> off)
    {
        var covered=Explorer.Covered(off);
        bool Visible(string id)=>!off.Contains(id) && !covered.Contains(id);
        string prefix=Tail switch{TailStyle.Fox=>"tail",TailStyle.Bunny=>"bunny",_=>"dragon"};
        List<Explorer.Bone> bones=IsBlock?
            [new("anchor",null,blockCentre,0),new("base","anchor",blockCentre,0,new("base",Vector3.UnitY*.5f,60,1,Weight:0))]:
            Explorer.Bones.Where(b=>b.Rule==null ||
            (b.Name.StartsWith("ear_")?Visible("fox_ears"):Visible("fox_tail") && b.Name.StartsWith(prefix))).ToList();
        if(!IsBlock && PackRig && Visible("trail_pack"))
            bones.Add(new("pack","spine",packCentre,0,new("pack",new(0,-.12f,0),60,1,Weight:0)));
        foreach(var node in Nodes){
            var parent=bones.FirstOrDefault(b=>b.Name==node.Parent);
            if(parent?.Rule==null)continue;
            // Siblings share the end of their parent. Rigid sockets contribute no length.
            var direction=parent;
            while(direction.Rule?.Reach==Vector3.Zero && direction.Parent!=null)
                direction=bones.First(b=>b.Name==direction.Parent);
            // Keep old extensions on ordinary gear sockets in their original direction.
            var vector=parent.Rule.Reach==Vector3.Zero && !Mechanical(node.Id) && node.Side==0
                ?new Vector3(0,-.3f,-1):direction.Rule?.Reach??Vector3.UnitY;
            var reach=node.Anchor?Vector3.Zero:Vector3.Normalize(vector)*(IsBlock?.25f:node.Side!=0 && !Mechanical(node.Id)?.19f:.10f);
            bones.Add(new(node.Id,node.Parent,parent.Pivot+parent.Rule.Reach,0,
                new JointRule(node.Id,reach,node.Anchor?0:Mechanical(node.Id)?60:20,node.Anchor || Mechanical(node.Id)?1:.82f,
                    Gravity:.4f,Weight:Mechanical(node.Id)?0:1)));
        }
        return bones;
    }
    public bool IsAnchor(string id)=>Nodes.Any(n=>n.Id==id && n.Anchor);
    public string NameOf(string id)=>Nodes.Find(n=>n.Id==id)?.Title??id;
    bool InUse(string name,string? except=null)=>Nodes.Any(n=>n.Id!=except &&
        string.Equals(n.Title??n.Id,name,StringComparison.OrdinalIgnoreCase));
    public bool Rename(string id,string title){
        int index=Nodes.FindIndex(n=>n.Id==id);
        title=title.Trim();
        if(index<0 || !Node.ValidTitle(title) || InUse(title,id))return false;
        Nodes[index]=Nodes[index] with{Title=title};
        return true;
    }
    public string Add(string parent,bool anchor)
    {
        int i=1;
        string type=anchor?"Anchor ":"Joint ";
        while(InUse(type+i))i++;
        string id=Node.NewId();
        Nodes.Add(new(id,parent,anchor,type+i));
        if(!anchor && Mechanical(id))Drives[id]=new JointDrive(60,1,0,Weight:0);
        return id;
    }
    public HashSet<string> Muted {get;set;}=[];
    public Dictionary<string,JointDrive> Drives {get;set;}=[];
    string? ParentId(string id)=>Nodes.Find(n=>n.Id==id)?.Parent ??
        Explorer.Bones.FirstOrDefault(b=>b.Name==id)?.Parent;

    public bool CanFollow(string id,string source)=>id!=source && !IsAnchor(id) && !IsAnchor(source) &&
        ParentId(id) is {} parent && ParentId(source)==parent &&
        Drives.GetValueOrDefault(source)?.Follow==null && !Drives.Values.Any(d=>d.Follow==id) &&
        (Drives.GetValueOrDefault(id)?.Follow is not {} old || old==source);

    public void Unlink(string id){
        if(Drives.TryGetValue(id,out var drive))Drives[id]=drive with{Follow=null,Mirror=false};
    }

    public void RemoveDrive(string id){
        Drives.Remove(id);
        foreach(var follower in Drives.Where(kv=>kv.Value.Follow==id).Select(kv=>kv.Key).ToArray())
            Unlink(follower);
    }
    public Dictionary<string,List<BlockChange>> Blocks {get;set;}=[];

    public static WearSettings Read(WearSettings? input,bool worldBlock=false)
    {
        var clean=new WearSettings{IsBlock=worldBlock,PackRig=!worldBlock && input?.PackRig==true};
        if(input==null)return clean;
        clean.Muted=Explorer.Outfit.Select(p=>p.Id).Where(id=>input.Muted?.Contains(id)==true).ToHashSet();
        if(Enum.IsDefined(input.Tail))clean.Tail=input.Tail;
        clean.Coat=Math.Clamp(input.Coat,0,4);clean.Dye=Math.Clamp(input.Dye,0,3);
        HashSet<string> valid=worldBlock?["base"]:Explorer.Bones.Where(b=>b.Rule!=null).Select(b=>b.Name).ToHashSet();
        if(clean.PackRig)valid.Add("pack");
        if(input.Nodes!=null)foreach(var node in input.Nodes.Take(32)){
            if(node==null || !node.Valid() || !valid.Contains(node.Parent) || !valid.Add(node.Id))continue;
            clean.Nodes.Add(node);
        }
        foreach(var name in valid){
            if(input.Drives?.GetValueOrDefault(name) is {} drive)clean.Drives[name]=drive.Bounded();
            if(input.Blocks?.GetValueOrDefault(name) is {Count:>0 and <=16} list &&
                list.All(c=>c!=null && c.Source>=0 && c.Source<16 && Enum.IsDefined(c.Shape) && c.Tint is null or <=0xffffff &&
                    new[]{c.X,c.Y,c.Z,c.Width,c.Height,c.Depth}.All(n=>n is >=-64 and <=64) && c.Turn is >=-180 and <=180))
                clean.Blocks[name]=list;
        }
        // Check the whole graph before removing invalid or cyclic links.
        var broken=clean.Drives.Where(kv=>kv.Value.Follow is {} source &&
            (!valid.Contains(source) || !clean.CanFollow(kv.Key,source))).Select(kv=>kv.Key).ToArray();
        foreach(string id in broken)clean.Unlink(id);
        return clean;
    }
    public WearSettings Copy()=>new(){IsBlock=IsBlock,PackRig=PackRig,Nodes=new(Nodes),Muted=new(Muted),Tail=Tail,Coat=Coat,Dye=Dye,Drives=new(Drives),
        Blocks=Blocks.ToDictionary(x=>x.Key,x=>x.Value.ToList())};

    public List<Explorer.Box> Parts(IReadOnlySet<string> off)
    {
        List<Explorer.Box> parts=IsBlock?
            [new("base","block",Matrix4x4.CreateTranslation(blockCentre),Vector3.One,0xa46b3e)]:
            Explorer.Build(off,tail:Tail);
        if(PackRig)for(int i=0;i<parts.Count;i++)
            if(parts[i].Layer=="trail_pack")parts[i]=parts[i] with{Joint="pack"};
        if(Nodes.Count>0){
            var bones=Bones(off);
            foreach(var node in Nodes){
                var bone=bones.FirstOrDefault(b=>b.Name==node.Id);
                if(node.Anchor || bone?.Rule==null)continue;
                var root=bone;
                while(root.Parent!=null && Nodes.Any(n=>n.Id==root.Name))root=bones.Single(b=>b.Name==root.Parent);
                string layer=IsBlock?"block":root.Name=="pack"?"trail_pack":root.Name.StartsWith("ear_")?"fox_ears":"fox_tail";
                if(node.Side!=0 && !Mechanical(node.Id)){
                    var axis=bone.Rule.Reach;
                    var direction=Vector3.Normalize(axis);
                    var turn=direction.Y<-.99999f?Matrix4x4.CreateRotationX(MathF.PI):Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(new Quaternion(
                        Vector3.Cross(Vector3.UnitY,direction),1+direction.Y)));
                    void Tip(float y,float width,float length,uint tint){
                        var position=turn*Matrix4x4.CreateTranslation(bone.Pivot+axis*y);
                        parts.Add(new(node.Id,layer,position,new Vector3(width,length,width),tint));
                    }
                    Tip(.25f,.092f,.114f,0xad5524);
                    Tip(.70f,.072f,.086f,0xe9b27c);
                    Tip(.94f,.051f,.044f,0xffe2b8);
                    continue;
                }
                if(node.Side!=0){
                    // The two jaws share a shaft. Offset the solids, not the socket, so
                    // opposite contact faces just meet when the joint angles reach zero.
                    var axis=bone.Rule.Reach;
                    float unit=axis.Length(),side=-node.Side*Math.Sign(axis.Y);
                    void Jaw(float x,float y,float w,float h,float d,uint tint){
                        var centre=bone.Pivot+axis*y+Vector3.UnitX*(unit*x*side);
                        parts.Add(new(node.Id,layer,Matrix4x4.CreateTranslation(centre),new Vector3(w,h,d)*unit,tint));
                    }
                    Jaw(.19f,.10f,.38f,.20f,.45f,0x596472);
                    Jaw(.30f,.53f,.16f,.66f,.32f,0xd69a49);
                    Jaw(.19f,.93f,.38f,.14f,.45f,0xaab6bd);
                    continue;
                }
                parts.Add(new(node.Id,layer,Matrix4x4.CreateTranslation(bone.Pivot+bone.Rule.Reach*.5f),
                    IsBlock?new Vector3(.125f,.25f,.125f):new Vector3(.11f),0xe1a657));
            }
        }
        foreach(var (joint,edits) in Blocks){
            var group=parts.Where(b=>b.Joint==joint).ToArray();
            if(group.Length==0)continue;
            // Ignore a stale edit after a stock part loses a block. Reset its
            // source list as well so the block picker cannot address a missing copy.
            if(edits.Any(e=>e.Source>=group.Length)){
                Blocks.Remove(joint);
                continue;
            }
            parts.RemoveAll(b=>b.Joint==joint);
            foreach(var edit in edits)parts.Add(edit.Apply(group[edit.Source],IsBlock));
        }
        // Keep the original attachment points, shading and cut of the coat.
        uint colour=Dye switch{
            1=>0xA96035,2=>0x9FA6B5,3=>0x617D3D,
            _=>Coat switch{1=>0x904B29,2=>0xA5ABB6,3=>0xF6AF20,4=>0x31B9D4,_=>0u}
        };
        if(colour!=0)for(int i=0;i<parts.Count;i++){
            var b=parts[i];
            if(b.Layer!="padded_tunic")continue;
            var light=Math.Clamp((b.Colour>>16)/158d,.32,1.38);
            uint Tint(int s)=>(uint)Math.Min(255,((colour>>s)&255)*light)<<s;
            parts[i]=b with {Colour=Tint(16)|Tint(8)|Tint(0)};
        }
        return parts;
    }
}
