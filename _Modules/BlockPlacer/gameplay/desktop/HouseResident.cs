using System.Numerics;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

// Optional working outfit for the house review. Keep the original tenant,
// skeleton, hair colour and tools available to the rest of the game.
internal static class HouseResident
{
    static GeometryModel3D? outfit;
    internal static GeometryModel3D Mesh(Tenant t,bool detail=true)=>t.Look==6 && detail
        ? outfit??=ExplorerModel.Bake(Workwear(t),false)[""] : NeighbourModel.Mesh(t);

    internal static List<Explorer.Box> Workwear(Tenant t){
        var parts=NeighbourModel.Parts(t);
        var rig=Explorer.JointTransforms();
        const uint plum=0x542337,oxblood=0x752639,ink=0x1a2732,marine=0x2e4351,
            blue=0x445f6d,honey=0xf5b859,brass=0xb66f37,leather=0x683829,ribbon=0xe65d68,ivory=0xffeacc;
        void Add(string joint,float x,float y,float z,float w,float h,float d,uint colour,float angle=0){
            var pose=Matrix4x4.CreateRotationZ(angle*MathF.PI/180)*
                Matrix4x4.CreateTranslation(new Vector3(x,Explorer.Height-y,z)/Explorer.Units)*rig[joint];
            parts.Add(new(joint,"house",pose,new(w/Explorer.Units,h/Explorer.Units,d/Explorer.Units),colour));
        }
        foreach(int s in new[]{-1,1}){
            string side=s<0?"right":"left",arm=side+"Shoulder",wrist=side+"Elbow",boot=side+"Knee";
            Add("neck",24*s,68,44,27,3,2,plum);
            Add("neck",35*s,66,44,7,3,2,plum,22*s);
            Add("neck",18*s,83,43,11,7,1,0x9a482c);
            Add("neck",16*s,73,44,4,5,2,ivory);
            Add("neck",29*s,91,40,11,2,2,0xdf7966);
            Add("neck",49*s,98,10,5,6,6,honey);
            Add("neck",49*s,105,10,3,9,4,brass);
            Add("neck",49*s,113,10,7,9,6,0x57b3a6);
            Add("spine",s*39,163,0,16,70,56,marine);
            Add("spine",s*34,164,38,10,72,7,ink,-s*8);
            Add("spine",s*34,167,42,3,64,3,honey,-s*8);
            Add("spine",s*21,133,28,34,12,14,blue,-s*21);
            Add(arm,s*59,158,0,44,58,52,marine);
            Add(arm,s*59,183,0,46,13,54,blue);
            Add(arm,s*59,186,0,47,4,55,ivory);
            Add(wrist,s*59,249,0,43,26,49,leather);
            foreach(int y in new[]{241,257})Add(wrist,s*59,y,0,45,4,51,brass);
            Add(wrist,s*59,249,26,9,8,3,honey);
            Add("anchor",s*32,232,0,10,18,64,leather);
            Add("anchor",s*32,231,33,5,5,3,honey);
            Add(boot,s*23,378,0,44,11,51,leather);
            Add(boot,s*23,382,26,15,9,4,brass);
            Add(boot,s*23,382,29,8,4,2,ink);
            Add(boot,s*23,435,12,47,4,76,leather);
            for(int j=0;j<4;j++)Add(boot,s*23,390+j*7,29,23,3,3,0xaf805d,j%2==0?12:-12);
        }
        Add("spine",0,161,-27,86,73,10,marine);
        Add("spine",0,188,-33,83,5,3,blue);
        Add("spine",0,152,-33,26,26,3,ink,45);
        Add("spine",0,152,-35,17,17,3,ivory,45);
        Add("spine",0,152,-37,9,9,3,ribbon,45);
        Add("anchor",0,262,33,84,58,6,marine);
        Add("anchor",0,287,37,84,5,3,blue);
        Add("anchor",-19,262,37,32,27,5,ink);
        Add("anchor",-19,251,40,31,4,3,honey);
        Add("anchor",33,249,41,24,26,11,leather);
        Add("anchor",33,242,48,26,11,5,brass);
        Add("anchor",33,245,52,6,6,4,honey);
        for(int j=0;j<6;j++){
            float a=j*1.0472f;
            Add("neck",46+MathF.Sin(a)*10,43+MathF.Cos(a)*10,61,10,10,10,j%2==0?ribbon:oxblood,j*60);
        }
        Add("neck",46,43,68,10,10,6,honey);
        Add("neck",55,28,55,4,64,5,brass,-39);
        Add("neck",75,4,56,11,11,10,honey,45);
        return parts;
    }
}
