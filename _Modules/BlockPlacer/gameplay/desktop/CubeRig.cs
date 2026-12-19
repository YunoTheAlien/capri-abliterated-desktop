using BlockPlacer.Gameplay;
using System.Text.Json;
using System.Windows.Media.Media3D;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // Read the same local cuboid recipes used to bake the field guide and review.
    // Rows run from the top of a face, following the existing Quad UVs.
    // A digit picks a dyeable pigment in this face's local palette.
    internal sealed record FacePaint(uint[] Inks,string[] Rows);
    sealed record BlockSpec(string Colour,double[] Pose,string? Slot=null,Dictionary<int,FacePaint>? Faces=null){
        public TameSlot Zone {get;}=Slot==null?default:Enum.Parse<TameSlot>(Slot.TrimStart('!'));
        public bool Visible(TameLook look)=>Slot==null || look.Has(Zone)!=Slot.StartsWith('!');
    }
    sealed record RigPart(string Name,string? Parent,double[] Pivot,BlockSpec[] Boxes);

    static void CubeRig(string name,MakeBone bone,TameLook look=default){
        using var stream=typeof(LandView).Assembly.GetManifestResourceStream(name+".json")!;
        ReadCubeRig(stream,bone,look);
    }

    // The offline reviewer bakes proposed species with the same geometry and
    // coat painter. A proposal needs no numeric world ID or production cache.
    internal static Joint[] ReviewRig(System.IO.Stream stream,TameLook look=default){
        List<Joint> joints=[];
        var edges=new CreatureEdges();
        ReadCubeRig(stream,(name,parent,x,y,z,draw)=>{
            edges.BeginBone();
            var batch=new Batch{joint=name,edges=edges};
            draw(batch);
            joints.Add(new(name,parent,new(x/32,y/32,z/32),batch.Build().Terrain));
            return joints.Count-1;
        },look);
        return joints.ToArray();
    }

    static void ReadCubeRig(System.IO.Stream stream,MakeBone bone,TameLook look=default){
        var parts=JsonSerializer.Deserialize<RigPart[]>(stream)!;
        Dictionary<string,int> parents=[];
        foreach(var part in parts){
            // Covered attachment leaves stay in the recipe and return on stow.
            bool Visible(BlockSpec box)=>part.Name is "Chest L" or "Chest R" && box.Slot=="!Body"
                ?!look.CoversChest:box.Visible(look);
            if(!part.Boxes.Any(Visible))continue;
            var p=part.Pivot;
            int parent=part.Parent==null?-1:parents[part.Parent];
            parents.Add(part.Name,bone(part.Name,parent,p[0],p[1],p[2],b=>{
                b.fabric=!b.spectral;
                foreach(var box in part.Boxes){
                    if(!Visible(box))continue;
                    var q=box.Pose;
                    var colour=box.Slot==null || box.Slot.StartsWith('!')?box.Colour:look.Material(box.Zone,box.Colour);
                    b.C(colour,q[0],q[1],q[2],q[3],q[4],q[5],q[6],q[7],q[8],box.Faces);
                }
            }));
        }
    }
    internal ModelVisual3D TechPreview(Animal actor,double time){
        var puppet=new Puppet(actor.Kind,mechanical:true);
        puppet.Update(actor,time,true);
        fauna.Children.Add(puppet.Root);
        return puppet.Root;
    }
}
