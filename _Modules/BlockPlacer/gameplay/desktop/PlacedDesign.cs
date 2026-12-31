using System.Numerics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using BlockPlacer.Rendering;
using Rotation=System.Numerics.Quaternion;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    readonly Dictionary<bool,BlockDesign?> designs=[];
    internal BlockDesign? SavedDesign=>DesignFor(NeonSeat);
    BlockDesign? DesignFor(bool neon){
        if(!designs.TryGetValue(neon,out var design)){
            var saved=LoadLocal<WearSettings>(BlockFileFor(neon));
            designs[neon]=design=saved==null?null:BakeDesign(WearSettings.Read(saved,true));
        }
        return design;
    }
    bool SaveBlock(){
        if(!SaveLocal(BlockFile,draft))return false;
        designs.Remove(NeonSeat);
        return true;
    }
    // Freeze one resting pose, including joint offsets. Never rewrite the author's rig.
    internal static BlockDesign BakeDesign(WearSettings rig){
        var off=new HashSet<string>();
        var bones=rig.Bones(off);
        var motion=new JointMotion(bones,bones.Select(b=>b.Name).ToHashSet(),rig.Drives);
        motion.Step(Matrix4x4.Identity);
        Vector3 min=new(float.MaxValue),max=new(float.MinValue);
        var parts=rig.Parts(off).Select(box=>{
            var pose=box.Pose*motion.Transforms[box.Joint];
            var span=(Vector3.Abs(Vector3.TransformNormal(Vector3.UnitX*box.Size.X,pose))+
                Vector3.Abs(Vector3.TransformNormal(Vector3.UnitY*box.Size.Y,pose))+
                Vector3.Abs(Vector3.TransformNormal(Vector3.UnitZ*box.Size.Z,pose)))*.5f;
            min=Vector3.Min(min,pose.Translation-span);max=Vector3.Max(max,pose.Translation+span);
            return new DesignPart(pose.Translation,box.Size,Rotation.Normalize(Rotation.CreateFromRotationMatrix(pose)),
                box.Colour,(byte)box.Shape);
        }).ToArray();
        var size=max-min;
        float scale=1/Math.Max(1,Math.Max(size.X,Math.Max(size.Y,size.Z)));
        var start=new Vector3((1-scale*size.X)/2,0,(1-scale*size.Z)/2);
        return new BlockDesign(parts.Select(p=>p with{Centre=start+(p.Centre-min)*scale,Size=p.Size*scale}).ToArray());
    }
    FrameworkElement BuildArt(Tile t,int size){
        if(t!=Tile.CustomBlock || SavedDesign is not {} design)return ItemArt(t,size);
        return BlockArt(design,size);
    }
    static FrameworkElement BlockArt(BlockDesign design,int size){
        var view=new Viewport3D{Width=size,Height=size,IsHitTestVisible=false,
            Camera=new OrthographicCamera(new(2,2,3),new(-1.5,-1.5,-2.5),new(0,1,0),1.8)};
        view.Children.Add(new ModelVisual3D{Content=Drawing.Light()});
        view.Children.Add(new ModelVisual3D{Content=LandView.DesignModel(design)});
        return view;
    }
}

sealed partial class LandView
{
    static readonly ConditionalWeakTable<BlockDesign,GeometryModel3D> designModels=new();
    internal static GeometryModel3D DesignModel(BlockDesign design)=>designModels.GetValue(design,d=>{
        // Older stairs and slabs store the lighter floor colour. Retain the
        // saved geometry and pose, but run the matching boards over both halves.
        bool finish=ColonyBlocks.Finished(d);
        uint Colour(DesignPart p){
            if(finish && p.Size.Y==.5f)
                foreach(var (rgb,family,key) in ColonyBlocks.TimberColours())
                    if(rgb==p.Colour && key=='G')return ColonyBlocks.Design(new("E",family)).Parts[0].Colour;
            return p.Colour;
        }
        return ExplorerModel.Make(d.Parts.Select(p=>new Explorer.Box("base","block",
            Matrix4x4.CreateFromQuaternion(p.Rotation)*Matrix4x4.CreateTranslation(p.Centre),p.Size,Colour(p),(BlockShape)p.Form)),finish);
    });
    static readonly ConditionalWeakTable<BlockDesign,Dictionary<int,GeometryModel3D>> illuminated=new();
    static GeometryModel3D LitDesign(BlockDesign design,int code){
        var model=DesignModel(design);
        if(code==0 || model.Material is not DiffuseMaterial surface)return model;
        var levels=illuminated.GetOrCreateValue(design);
        if(levels.TryGetValue(code,out var found))return found;
        var material=new MaterialGroup{Children={surface,new EmissiveMaterial(surface.Brush){Color=LightTint(code)}}};
        var result=new GeometryModel3D(model.Geometry,material);
        result.Freeze();
        return levels[code]=result;
    }
    // Share the original vertices and UVs. Only the triangles of the face
    // looking into lit air get its emissive material, even on a thin wall.
    static readonly ConditionalWeakTable<BlockDesign,Dictionary<(int Face,int Light),GeometryModel3D>> wallFaces=new();
    internal static GeometryModel3D DesignFace(BlockDesign design,int face,int code){
        var faces=wallFaces.GetOrCreateValue(design);
        if(faces.TryGetValue((face,code),out var result))return result;
        var model=LitDesign(design,code);
        if(code==0){
            var whole=(MeshGeometry3D)model.Geometry;
            var part=new MeshGeometry3D{Positions=whole.Positions,Normals=whole.Normals,TextureCoordinates=whole.TextureCoordinates};
            var d=sides[face];
            foreach(int i in whole.TriangleIndices){
                var n=whole.Normals[i];
                if(n.X*d.X+n.Y*d.Y+n.Z*d.Z>.99)part.TriangleIndices.Add(i);
            }
            result=new(part,model.Material);
        }else result=new(DesignFace(design,face,0).Geometry,model.Material);
        result.Freeze();
        return faces[(face,code)]=result;
    }
    sealed partial class Batch
    {
        public void WallFace(BlockDesign design,int face,int code,int x,int y,int z){
            (produce??=[]).Add(new Model3DGroup{Children={DesignFace(design,face,code)},Transform=new TranslateTransform3D(x,y,z)});
        }
        public void Design(BlockDesign design,int x,int y,int z){
            (produce??=[]).Add(new Model3DGroup{Children={LitDesign(design,light)},Transform=new TranslateTransform3D(x,y,z)});
        }
    }
}
