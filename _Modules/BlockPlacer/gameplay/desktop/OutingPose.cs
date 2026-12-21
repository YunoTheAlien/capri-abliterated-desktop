using System.Numerics;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using BlockPlacer.Rendering;
using Quaternion=System.Numerics.Quaternion;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    static readonly Dictionary<(int,long,OutingKind?,Tile,bool),Model3DGroup> activities=[];
    static ToolShape? wharfRod;
    // The wharf checks for open water one block in front of each resident.
    // Keep the float upright as the rod tilts, with the line fixed to its eye.
    static Model3D WharfFloat(Vector3 eye){
        var b=new Batch();
        double x=eye.X*32,water=(Valley.WaterSurface-1)*32,z=41;
        double rise=eye.Y*32-water-4,run=eye.Z*32-z;
        double length=Math.Sqrt(rise*rise+run*run);
        b.C("#F1D7A0",x,water+4+(rise-length)/2,z+run/2,.45,length,.45,Math.Atan2(run,rise)*180/Math.PI);
        b.C("#AD2421",x,water+3,z,1.5,1,1.5);
        b.C("#F04C32",x,water+1,z,3.5,2,3.5);
        b.C("#FFF0CC",x,water-1,z,3.5,2,3.5);
        return b.Build().Terrain;
    }
    static Model3DGroup TeaCup(){
        var batch=new Batch();
        batch.C("#9F5036",0,-1,0,5,5,5);
        batch.C("#FAE5BD",0,4,0,5.6,1,5.6);
        batch.C("#70321A",0,5,0,4.5,.1,4.5);
        batch.C("#F2B36F",0,1,0,5.1,.6,5.1);
        batch.C("#B8734C",-3.5,0,0,2,1,1);
        batch.C("#B8734C",-3.5,3,0,2,1,1);
        batch.C("#B8734C",-4,1,0,1,2,1);
        return batch.Build().Terrain;
    }
    static Model3DGroup HoldingPose(Tenant person,OutingKind? kind,Tile parcel=Tile.Air,bool casting=false){
        var key=(person.Look,NeighbourModel.Gear(person),kind,parcel,casting);
        if(activities.TryGetValue(key,out var cached))return cached;
        // Pose the clothed arm around its original shoulder and elbow. The
        // existing tool grip is in bind space, just like a player attachment.
        bool tea=kind==OutingKind.Tea,carrying=parcel!=Tile.Air;
        var neutral=Explorer.JointTransforms();
        var rig=Explorer.JointTransforms(new Dictionary<string,Quaternion>{
            ["rightShoulder"]=Quaternion.CreateFromAxisAngle(Vector3.UnitX,tea?-.27f:-.48f),
            ["rightElbow"]=Quaternion.CreateFromAxisAngle(Vector3.UnitX,tea?-1.82f:carrying?-1.16f:-.87f)
        });
        var boxes=NeighbourModel.Parts(person);
        for(int i=0;i<boxes.Count;i++){
            var part=boxes[i];
            if(part.Joint is not ("rightShoulder" or "rightElbow"))continue;
            Matrix4x4.Invert(neutral[part.Joint],out var inverse);
            boxes[i]=part with{Pose=part.Pose*inverse*rig[part.Joint]};
        }
        var group=new Model3DGroup();
        group.Children.Add(ExplorerModel.Bake(boxes,false,small:true)[""]);
        var hand=Vector3.Transform(Explorer.ToolGrip.At,rig[Explorer.ToolGrip.Joint]);
        var prop=casting?(wharfRod??=AnglingRod(true)).Body:
            carrying?CarryModel(new(parcel)):tea?TeaCup():Tool(kind==OutingKind.Fishing?Tile.FishingRod:Tile.Pick).Body;
        var offset=Matrix4x4.CreateRotationX(casting?.85f:kind==OutingKind.Fishing?1.06f:tea?0:.31f);
        if(carrying){
            var b=prop.Bounds;
            var size=(float)Math.Max(b.SizeX,Math.Max(b.SizeY,b.SizeZ));
            offset=Matrix4x4.CreateTranslation(-(float)(b.X+b.SizeX/2),-(float)b.Y,-(float)(b.Z+b.SizeZ/2))*
                Matrix4x4.CreateScale(.32f/size)*Matrix4x4.CreateTranslation(0,.045f,0);
        }
        var mount=offset*Matrix4x4.CreateTranslation(hand);
        group.Children.Add(new Model3DGroup{Transform=Drawing.Transform(mount),Children={prop}});
        if(casting)group.Children.Add(WharfFloat(Vector3.Transform(wharfRod!.Tip,mount)));
        group.Freeze();
        if(activities.Count>=24)activities.Remove(activities.Keys.First());
        return activities[key]=group;
    }
}
