using System.Numerics;

namespace BlockPlacer.Rendering;

// Bind pose measured from turnaround 2274. Front is +Z. One block spans 256 authoring
// units. Coordinates below run down from the crown and are converted once at assembly.
public enum BlockShape { Box, Wedge, Chamfer, Frame }
public enum TailStyle { Fox,Bunny,Dragon }

public static class Explorer
{
    public const float Units=256,Height=446;
    public sealed record Bone(string Name,string? Parent,Vector3 Pivot,float RestAngle,JointRule? Rule=null);
    public sealed record Part(string Id,string Name,string[]? Replaces=null,string[]? Hides=null,bool Default=true);
    public readonly record struct Box(string Joint,string Layer,Matrix4x4 Pose,Vector3 Size,uint Colour,BlockShape Shape=BlockShape.Box);
    public sealed record Socket(string Joint,Vector3 At);
    public sealed record Attachment(string Layer,string Socket,Vector3 Offset,Vector3 Size,uint Colour,Quaternion Rotation);
    // Palm centre in the same authoring coordinates as the fingers below.
    public static readonly Socket ToolGrip=new("rightElbow",Point(-59,269,9));
    public static readonly IReadOnlyDictionary<string,Socket> Sockets=new Dictionary<string,Socket>{
        ["chest_"]=new("spine",Point(0,163,0)),["body_feature_"]=new("spine",Point(0,167,25)),
        ["back_"]=new("spine",Point(0,163,-26)),["tail_"]=new("anchor",Point(0,243,-26)),
        ["head_"]=new("neck",Point(0,36,0)),["neckwear_"]=new("neck",Point(0,118,0)),
        ["ear_left_"]=new("neck",Point(44,82,0)),["ear_right_"]=new("neck",Point(-44,82,0))
    };
    public static readonly Part[] Outfit=[
        new("trail_helm","Helm",Hides:["adventurer_hair","fox_ears"],Default:false),
        new("padded_tunic","Chest",["torso","waist","upperArm"],["body_feature"]),
        new("trail_trousers","Legs",["thigh"]),new("trail_boots","Boots",["shin","foot"]),
        new("adventurer_hair","Hair"),new("trail_scarf","Scarf"),
        new("trail_bracers","Bracers"),new("trail_gloves","Gloves"),
        new("trail_pack","Backpack"),new("fox_ears","Ears",Default:false),new("fox_tail","Tail",Default:false),
        new("drake_head","Head form",["head"],["trail_helm","adventurer_hair","fox_ears"],false)
    ];

    static Vector3 Point(float x,float y,float z)=>new Vector3(x,Height-y,z)/Units;
    static Bone Joint(string name,string? parent,float x,float y,float angle=0)=>
        new(name,parent,Point(x,y,0),angle*MathF.PI/180);
    static IEnumerable<Bone> Skeleton()
    {
        yield return Joint("anchor",null,0,235);
        yield return Joint("lowerTorso","anchor",0,235);
        yield return Joint("spine","lowerTorso",0,190);
        yield return Joint("neck","spine",0,112);
        foreach(int side in new[]{-1,1}){
            string prefix=side>0?"left":"right";
            yield return Joint(prefix+"Shoulder","spine",59*side,139,10*side);
            yield return Joint(prefix+"Elbow",prefix+"Shoulder",59*side,195);
            yield return Joint(prefix+"Hip","anchor",23*side,241,4*side);
            yield return Joint(prefix+"Knee",prefix+"Hip",23*side,323,-3*side);
        }
    }
    public static readonly IReadOnlyList<Bone> Bones=Skeleton().Concat(WearableJoints()).ToArray();
    const int dragonLinks=11;
    static Vector3 DragonPoint(float i)
    {
        float t=i/dragonLinks;
        return Point(55*(1-MathF.Cos(t*MathF.PI)),243+113*MathF.Sin(2.8f*t),-26-90*(1-MathF.Exp(-3.2f*t)));
    }
    static IEnumerable<Bone> WearableJoints()
    {
        // End offsets are relative to the previous pivot, in the same units as the cuboids.
        var socket=Sockets["tail_"];
        foreach(var bone in Chain(socket,
            new("tail1",new Vector3(24,-40,-36)/Units,19,.85f,12,0),
            new("tail2",new Vector3(37,-2,-27)/Units,23,.76f,12,-.9f),
            new("tail3",new Vector3(48,49,-27)/Units,27,.67f,12,-1.8f)))yield return bone;
        var dragon=Enumerable.Range(0,dragonLinks).Select(n=>new JointRule("dragon"+(n+1),
            DragonPoint(n+1)-DragonPoint(n),10,.94f-n*.018f,3.5f,-n*.36f,.13f)).ToArray();
        foreach(var bone in Chain(socket,dragon))yield return bone;
        foreach(var bone in Chain(socket,new JointRule("bunny",new Vector3(0,-13,-32)/Units,14,.78f)))yield return bone;
        foreach(int s in new[]{-1,1}){
            string side=s>0?"left":"right";
            var ear=Sockets["ear_"+side+"_"];
            var root=ear with {At=ear.At+new Vector3(-4*s,57,7)/Units};
            foreach(var bone in Chain(root,new JointRule("ear_"+side,new Vector3(12*s,38,0)/Units,5,.99f)))yield return bone;
        }
    }

    public static IEnumerable<Bone> Chain(Socket root,params JointRule[] links)
    {
        foreach(var link in links){
            yield return new(link.Name,root.Joint,root.At,0,link);
            root=new(link.Name,root.At+link.Reach);
        }
    }

    // Later form overrides take precedence. Suppression does not edit the saved selection.
    public static HashSet<string> Covered(IReadOnlySet<string> hidden)
    {
        var result=new HashSet<string>();
        foreach(var part in Outfit.Reverse())
            if(!hidden.Contains(part.Id) && !result.Contains(part.Id) && part.Hides!=null)
                result.UnionWith(part.Hides);
        return result;
    }

    // Offsets are relative to the bind pose. Garment extensions (including the hem)
    // follow their named bone. Hiding layers never changes pivots or limb lengths.
    public static IReadOnlyDictionary<string,Matrix4x4> JointTransforms(IReadOnlyDictionary<string,Quaternion>? rotations=null){
        var rig=new Dictionary<string,Matrix4x4>();
        foreach(var bone in Bones){
            var q=rotations?.GetValueOrDefault(bone.Name,Quaternion.Identity)??Quaternion.Identity;
            rig[bone.Name]=Matrix4x4.CreateTranslation(-bone.Pivot)*Matrix4x4.CreateFromQuaternion(q)*
                Matrix4x4.CreateRotationZ(bone.RestAngle)*Matrix4x4.CreateTranslation(bone.Pivot)*
                (bone.Parent==null?Matrix4x4.Identity:rig[bone.Parent]);
        }
        return rig;
    }
    public static List<Box> Build(IReadOnlySet<string> hidden,IReadOnlyDictionary<string,Quaternion>? rotations=null,
        IEnumerable<Attachment>? attachments=null,TailStyle tail=TailStyle.Fox)
    {
        var rig=JointTransforms(rotations);
        var shown=Outfit.Where(part=>!hidden.Contains(part.Id)).ToArray();
        var covered=Covered(hidden);
        var replaced=shown.Where(p=>!covered.Contains(p.Id)).SelectMany(part=>part.Replaces??[]).ToHashSet();
        var boxes=new List<Box>();
        string joint="neck",layer="";
        void B(float x,float y,float z,float w,float h,float d,uint colour,float turn=0)
        {
            if(layer.Length>0 && (hidden.Contains(layer) || covered.Contains(layer)))return;
            var pose=Matrix4x4.CreateRotationZ(turn*MathF.PI/180)*Matrix4x4.CreateTranslation(Point(x,y,z))*rig[joint];
            boxes.Add(new(joint,layer,pose,new Vector3(w,h,d)/Units,colour));
        }
        const uint skin=0xf6b783,cream=0xdac399,leather=0x794124,edge=0x432416,brass=0xe6a447;
        B(0,116,0,44,25,43,0xc28456);
        if(!replaced.Contains("head")){
            B(0,73,0,90,74,79,skin);
            foreach(int s in new[]{-1,1}){
                B(47*s,88,0,7,22,18,0xe49c6c);
                B(24*s,78,40,23,21,2,0xfff3dc);
                B(18*s,77,41.5f,12,22,2,0x492518);
                B(18*s,71,42.7f,12,8,1,0x321a13);
                B(20*s,74,43.4f,2,4,1,0x986247);
                B(24*s,60,42,25,9,5,0x482213,3*s);
            }
        }
        layer="drake_head";
        B(0,69,0,97,74,86,0x246358);
        B(0,98,32,71,22,86,0xc69963);
        B(0,82,54,69,20,59,0x338578);
        B(0,72,44,45,14,34,0x368e7c);
        B(0,93,76,65,4,6,0x281b19);
        B(0,36,-12,75,22,68,0x2d776b);
        for(int n=0;n<4;n++)B(0,29-n*3,-n*17+17,13,13+n*3,15,0xb88543);
        foreach(int s in new[]{-1,1}){
            B(33*s,62,45,20,17,8,0xffc843);
            B(31*s,62,50,6,16,4,0x271d11);
            B(35*s,51,43,32,10,18,0x184139,16*s);
            B(20*s,78,84,11,6,4,0x173830);
            B(50*s,78,6,15,26,54,0x2e7863);
            B(55*s,64,-25,23,15,47,0x429484,22*s);
            B(43*s,36,-19,22,26,26,0xa7703b,24*s);
            B(52*s,22,-33,16,22,23,0xd3ad78,24*s);
            B(58*s,11,-47,10,15,23,0xffdca2,18*s);
            B(37*s,89,59,7,13,9,0xffebbe);
        }
        layer="fox_ears";
        foreach(int s in new[]{-1,1}){
            joint=s>0?"ear_left":"ear_right";
            for(int n=0;n<4;n++){
                B((40+n*4)*s,22-n*10,7,35-n*8,14,24-n*3,n<3?0x9b4d22u:edge);
                if(n<3)B((40+n*4)*s,22-n*10,19,20-n*7,10,4,0xf5ba93);
            }
        }
        joint="neck";layer="adventurer_hair";
        // Recessed temples, stepped locks and an asymmetric fringe outside the face.
        B(0,32,-1,105,29,96,0x512a18);
        B(0,18,-6,83,19,77,0x733d23);
        B(2,8,-6,28,16,46,0x854523);
        B(-22,15,25,30,16,31,0x6b371d);
        B(18,17,24,29,15,34,0x814420);
        B(5,10,38,27,20,29,0x94502a);
        B(-35,22,34,20,20,24,0x7f4728);
        B(-21,27,43,38,20,24,0x6a371e);
        B(-26,34,50,25,13,20,0x854723);
        B(-20,46,46,27,16,18,0x582b17);
        B(-35,53,50,25,17,18,0x572d18);
        B(-43,43,40,21,24,25,0x703a1d);
        B(-45,54,46,17,23,21,0x4f2816);
        B(-3,31,50,24,19,23,0x793d20);
        B(24,30,44,24,17,19,0x7e4222);
        B(38,37,42,21,16,25,0x65341b);
        B(48,50,39,17,23,24,0x582c16);
        B(0,63,-45,94,64,10,0x442215);
        uint[] locks=[0x582c19,0x70371a,0x80441f,0x643419,0x502614];
        for(int i=-2;i<=2;i++){
            B(i*20,28+Math.Abs(i)*6,-44,20,23,20,locks[i+2]);
            B(i*19,52+(i%2)*4,-49,19,23,18,locks[3-i%2]);
            B(i*18,77-i%2*3,-46,18,24,14,locks[1+i%2]);
        }
        B(-7,34,-55,24,24,16,0x71381b);
        B(11,56,-56,23,25,14,0x68341a);
        B(-5,74,-53,24,19,13,0x4d2717);
        B(0,90,-45,69,18,13,0x3c1f12);
        foreach(int s in new[]{-1,1}){
            B(51*s,56,-5,12,41,77,0x522913);
            B(52*s,36,-5,16,25,65,0x633116);
            B(57*s,45,17,15,20,29,0x74401e);
            B(58*s,56,-8,13,22,24,0x633417);
            B(53*s,68,-29,16,28,25,0x512911);
            B(50*s,76,21,10,27,19,0x492619);
            B(49*s,88,-24,10,17,21,0x422012);
            B(46*s,28,-27,18,17,29,0x7c411d);
        }
        layer="trail_helm";
        B(0,34,0,107,27,97,0x673923);
        B(0,19,0,89,13,83,0x855031);
        B(0,44,0,112,13,102,0x442719);
        B(0,44,51,110,5,6,0xc4853b);
        B(0,30,49,14,39,8,0x995e32);
        B(0,43,55,11,11,6,brass);
        B(0,64,-44,102,41,12,edge);
        foreach(int s in new[]{-1,1}){
            B(s*51,62,0,11,38,83,leather);
            B(s*49,80,32,13,42,26,edge);
            B(s*48,82,44,11,34,5,0x8b4b27);
            B(s*58,64,16,6,11,11,brass);
            B(s*37,43,55,6,6,3,brass);
        }
        joint="spine";layer="";
        if(!replaced.Contains("torso")){
            B(0,175,0,79,97,49,cream);
            B(0,150,0,105,34,34,0xb49a73);
        }
        joint="lowerTorso";
        if(!replaced.Contains("waist"))B(0,221,0,81,22,51,0x97724f);
        joint="anchor";
        B(0,241,0,81,30,51,0x3b3540);
        joint="spine";layer="padded_tunic";
        B(0,174,0,84,90,55,0xba9565);
        B(0,152,0,108,35,41,0xb3986c);
        B(0,197,28,57,37,3,0xd2ae7c);
        B(0,201,31,65,8,6,0x573018);
        B(0,155,-28,88,56,7,edge);
        foreach(int s in new[]{-1,1}){
            B(s*34,175,24,17,88,19,0x65351b);
            B(s*36,175,33,13,73,6,leather);
            B(s*44,160,2,8,63,60,edge);
        }
        B(-4,178,37,15,99,8,edge,-40);
        B(-3,178,42,12,97,3,0x754025,-40);
        layer="trail_scarf";
        B(0,129,0,95,25,83,0xbe7213);
        B(0,122,3,88,14,84,0xe29b20);
        B(-29,120,44,19,11,15,0xebad28);
        B(2,133,40,82,15,20,0xba710c);
        B(-22,124,44,44,14,17,0xd89319);
        B(11,132,46,30,18,17,0xefa720);
        B(23,160,43,15,56,11,0xc48213);
        B(22,183,45,16,10,12,0xe2980c);
        B(-11,145,44,24,12,13,0xd28b12);
        layer="trail_pack";
        B(0,182,-53,78,92,48,edge);
        B(0,184,-60,73,81,44,leather);
        B(0,154,-62,81,35,52,0x8f4d29);
        B(0,172,-87,78,6,6,0x502815);
        B(0,206,-84,66,31,12,0x673217);
        B(0,175,-91,16,30,8,edge);
        B(0,177,-96,12,14,6,brass);
        foreach(int s in new[]{-1,1}){
            B(s*39,198,-55,11,43,36,0x66321b);
            B(s*39,182,-55,13,14,39,0x88441d);
            B(s*30,136,-4,14,21,93,edge);
        }
        // Hang the full chest from the spine, including its pouches and overlapping hem.
        joint="spine";layer="padded_tunic";
        B(0,223,0,85,34,57,0x6e3b1e);
        B(0,238,0,96,20,71,edge);
        B(0,234,36,94,10,7,0x724224);
        B(0,238,41,31,26,8,brass);
        B(0,238,46,17,14,4,0x432417);
        B(5,238,49,9,3,3,0xba7b2e);
        foreach(int s in new[]{-1,1}){
            B(s*36,232,26,22,56,19,0x572c18);
            B(s*38,254,27,18,22,20,0x703918);
            B(37*s,249,39,25,37,17,0x723b1b);
            B(37*s,239,45,27,17,11,0x874823);
            B(37*s,246,53,7,7,5,brass);
        }
        // Keep the existing slot ID in the save. The selected style supplies its own chain.
        layer="fox_tail";
        if(tail==TailStyle.Dragon){
            for(int i=0;i<dragonLinks;i++){
                joint="dragon"+(i+1);
                var mid=DragonPoint(i+.5f)*Units;
                float width=43-2.45f*i,y=Height-mid.Y;
                uint scale=i%2==0?0x246453u:0x337d68u;
                B(mid.X,y,mid.Z,width,width+5,width,scale,i*6);
                B(mid.X,y+3,mid.Z+width*.38f,width*.74f,width*.76f,width*.36f,0xc59860,i*6);
                if(i%2==0)B(mid.X,y-3,mid.Z-width*.54f,11,12,16,i==10?brass:0xe6ce96,i*6);
            }
        }else if(tail==TailStyle.Bunny){
            joint="bunny";
            B(0,257,-43,26,23,31,0xc9976c);
            B(0,256,-55,36,35,28,0xffe6bd);
            B(0,242,-55,23,15,19,0xfff4dc);
            B(0,259,-67,25,25,17,0xf6d2a7,12);
            B(-12,250,-68,13,17,12,0xfff0cd,-10);
            B(19,258,-54,10,20,19,0xf2cca5);
            B(-19,260,-56,11,18,21,0xf1c99f);
            B(-2,272,-57,19,12,18,0xe4b98c);
        }else for(int i=0;i<9;i++){
            joint=i<3?"tail1":i<6?"tail2":"tail3";
            float width=i<6?26+5*i:47-10*(i-6);
            B(8*i+.56f*i*i,243+i*23-i*i*2.8f,-40-i*9,width,1.1f*width,31,
                i>5?0xfad097u:i<3?0x803918u:0xb35621u,i*9-18);
        }
        foreach(int s in new[]{-1,1}){
            string side=s>0?"left":"right";
            int x=s*59;
            joint=side+"Shoulder";layer="";
            if(!replaced.Contains("upperArm"))B(x,163,0,31,66,37,0xc3a77e);
            layer="padded_tunic";
            B(x,153,0,38,41,49,cream);
            B(x,180,0,35,24,44,0xb79a74);
            B(x+3*s,165,24,18,18,3,0xd0b88f);
            joint=side+"Elbow";layer="";
            B(x,220,0,30,59,36,skin);
            B(x,267,2,29,49,35,skin);
            layer="padded_tunic";
            B(x,196,0,42,21,49,0xe2c89c);
            B(x,205,0,41,5,48,0xb69871);
            layer="trail_bracers";
            B(x,241,0,37,27,44,0x532b17);
            B(x,232,0,41,15,47,0x794122);
            B(x,252,0,39,11,47,0x432416);
            B(x+20*s,242,1,6,12,12,0xb97e37);
            layer="trail_gloves";
            B(x,269,1,35,28,42,0x5b311d);
            B(x-16*s,267,9,10,22,25,0x7a4425);
            B(x+7*s,268,22,16,19,5,0x724126);
            B(x,281,0,34,6,43,0x472617);
            for(int i=-1;i<=1;i++)B(x+i*10,290,12,9,13,21,skin);
            x=s*23;
            joint=side+"Hip";layer="";
            if(!replaced.Contains("thigh"))B(x,285,0,37,84,39,0x363340);
            layer="trail_trousers";
            B(x,284,0,43,83,48,0x353342);
            B(x,268,23,42,23,4,0x403b4c);
            B(x+s*9,301,24,24,22,2,0x3b3948);
            B(x,321,0,42,16,49,0x302e3d);
            joint=side+"Knee";layer="";
            if(!replaced.Contains("shin"))B(x,365,0,35,92,38,0x383440);
            if(!replaced.Contains("foot"))B(x,420,8,39,39,55,0x442918);
            layer="trail_trousers";
            B(x,345,0,42,44,46,0x3a3746);
            B(x,361,0,43,12,47,0x322f3c);
            layer="trail_boots";
            B(x,375,0,41,110,43,0x693719);
            B(x,401,0,43,9,46,0x57301a);
            B(x+s*9,386,25,18,33,5,0x7b4421);
            B(x,360,0,51,25,60,0xc79e6b);
            B(x,369,0,50,7,59,0x987149);
            B(x,421,9,46,30,69,0x572d17);
            B(x,429,21,48,21,65,0x713e20);
            B(x,419,30,43,12,40,0x844722);
            B(x,425,52,44,6,5,0x794324);
            B(x,440,14,49,11,81,0x3c2317);
        }
        if(attachments!=null)foreach(var a in attachments){
            if(hidden.Contains(a.Layer) || covered.Contains(a.Layer))continue;
            var socket=Sockets[a.Socket];
            var pose=Matrix4x4.CreateFromQuaternion(a.Rotation)*Matrix4x4.CreateTranslation(socket.At+a.Offset)*rig[socket.Joint];
            boxes.Add(new(socket.Joint,a.Layer,pose,a.Size,a.Colour));
        }
        return boxes;
    }
}
