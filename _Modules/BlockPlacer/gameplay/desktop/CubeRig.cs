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
    sealed record WingSpec(string Profile,bool Basin,double Scale,double Height,string[] Palette);
    sealed record RigPart(string Name,string? Parent,double[] Pivot,BlockSpec[] Boxes,WingSpec? Wings=null);

    static void CubeRig(string name,MakeBone bone,TameLook look=default){
        using var stream=typeof(LandView).Assembly.GetManifestResourceStream(name+".json")!;
        ReadCubeRig(stream,bone,look);
    }

    // The offline reviewer bakes proposed species with the same geometry and
    // coat painter. A proposal needs no numeric world ID or production cache.
    internal static Joint[] ReviewRig(System.IO.Stream stream,TameLook look=default){
        List<Joint> joints=[];
        var edges=new CreatureEdges();
        var wings=ReadCubeRig(stream,(name,parent,x,y,z,draw)=>{
            edges.BeginBone();
            var batch=new Batch{joint=name,edges=edges};
            draw(batch);
            joints.Add(new(name,parent,new(x/32,y/32,z/32),batch.Build().Terrain));
            return joints.Count-1;
        },look);
        if(wings!=null){
            // Reuse the articulated drake rig. Map both geometry and joint pivots
            // to the proposal's spine so the two folding seams stay welded.
            var m=Matrix3D.Identity;
            double scale=wings.Scale;
            m.Scale(new(scale,scale,scale));
            m.Translate(new(0,joints[0].Pivot.Y-17*scale/32,0));
            int Attach(string name,int parent,double x,double y,double z,Action<Batch> draw){
                edges.BeginBone();
                var batch=new Batch{joint=name,edges=edges};
                draw(batch);
                var group=new Model3DGroup{Transform=new MatrixTransform3D(m)};
                group.Children.Add(batch.Build().Terrain);
                joints.Add(new(name,parent,m.Transform(new Point3D(x/32,y/32,z/32)),group));
                return joints.Count-1;
            }
            new Carver(Species.Drake,wings.Basin,Attach).ReviewWings(wings);
            FitAdultHeight(joints,wings.Height);
        }
        return joints.ToArray();
    }

    sealed partial class Carver
    {
        public void ReviewWings(WingSpec wings){
            var c=wings.Palette;
            // Keep the middle finger on the shared folding axis.
            (double D,double R)[] fingers=wings.Profile switch{
                "Spring"=>[(4,37),(14,36),(24,32),(26,17),(22,4)],
                "Mangrove"=>[(-1,44),(9,43),(24,32),(29,23),(31,11),(29,0)],
                "Cliff"=>[(-7,68),(9,47),(24,32),(24,13)],
                _=>throw new ArgumentException(wings.Profile)
            };
            foreach(int s in sides)
                DragonWing(0,s,DragonShape.River,c[0],c[1],c[2],c[3],c[4],c[5],c[6],c[7],c[8],c[9],fingers);
        }
    }

    static WingSpec? ReadCubeRig(System.IO.Stream stream,MakeBone bone,TameLook look=default){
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
        return parts[0].Wings;
    }
    internal ModelVisual3D TechPreview(Animal actor,double time){
        var puppet=new Puppet(actor.Kind,mechanical:true);
        puppet.Update(actor,time,true);
        fauna.Children.Add(puppet.Root);
        return puppet.Root;
    }
}
