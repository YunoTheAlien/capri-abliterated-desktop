using BlockPlacer.Gameplay;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using static BlockPlacer.Gameplay.Species;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // Symmetric pieces authored in 32nds, looking along +Z. All cuboids on
    // the same bone share a mesh. World, roster and hologram share the rig.
    internal sealed record Joint(string Name,int Parent,Point3D Pivot,Model3D Mesh);
    static readonly Dictionary<(Species,bool,bool,bool,bool,CoatPair,TameLook),Joint[]> rigs=[];
    // A long breeding session can preview eleven additional looks per form.
    // Limit those cached variants. A visible puppet retains its own rig.
    const int familyLimit=64;
    static readonly Queue<(Species,bool,bool,bool,bool,CoatPair,TameLook)> families=[];
    internal static int CachedFamilies=>families.Count;
    internal static int CachedRigs=>rigs.Count;
    // A mixed or pearl coat, or any worn look, makes a family variant held in the limited queue.
    static bool Family(CoatPair palette,TameLook look)=>
        look!=default || palette!=CoatPalette.Original && (palette.First!=palette.Second || palette.First==CoatPalette.Pearl);
    // True when Rig would find these arguments in the cache. A hologram or a machine has only the original coat.
    static bool RigCached(Species species,bool ghost,bool merged,bool crystal,bool mechanical,CoatPair palette,TameLook look)=>
        rigs.ContainsKey((species,ghost,merged,crystal,mechanical,ghost || mechanical?CoatPalette.Original:palette,look));
    internal static Joint[] Rig(Species species,bool ghost=false,bool merged=false,bool crystal=false,bool mechanical=false,
            CoatPair palette=default,TameLook look=default){
        if(ghost || mechanical)palette=CoatPalette.Original;
        var key=(species,ghost,merged,crystal,mechanical,palette,look);
        if(rigs.TryGetValue(key,out var ready))return ready;
        if(Family(palette,look)){
            if(families.Count>=familyLimit)rigs.Remove(families.Dequeue());
            families.Enqueue(key);
        }
        if(!ghost && !mechanical && AnimalHarness.Fits(species) &&
                (look.Has(TameSlot.Body) || look.Has(TameSlot.Harness))){
            // Attach after height fitting and coat selection. Share the frozen
            // animal geometry, never tint the hardware or mutate the naked rig.
            var dressed=(Joint[])Rig(species,merged:merged,crystal:crystal,palette:palette).Clone();
            AnimalHarness.Attach(dressed,species,crystal,merged,look);
            return rigs[key]=dressed;
        }
        if(palette!=CoatPalette.Original){
            // Reuse the approved geometry, joint transforms and UVs for all siblings.
            var original=Rig(species,merged:merged,crystal:crystal,look:look);
            // The lambda takes a local, so a call answered from the cache above allocates nothing.
            var coat=palette;
            var variant=original.Select(j=>j with {Mesh=Batch.Recoat(j.Mesh,coat)}).ToArray();
            return rigs[key]=variant;
        }
        if(merged && !ghost && species==Harpy){
            // Keep one frozen root at distance without reverting to the spread bind pose.
            var group=new Model3DGroup();
            var source=Rig(species,crystal:crystal,look:look);
            var matrices=new Matrix3D[source.Length];
            for(int i=0;i<source.Length;i++){
                var j=source[i];
                var m=JointMatrix(j,CreatureMotion.Turn(species,CreatureMove.Idle,j.Name,i,0));
                if(j.Parent>=0)m*=matrices[j.Parent];
                matrices[i]=m;
                group.Children.Add(new Model3DGroup{Transform=new MatrixTransform3D(m),Children={j.Mesh}});
            }
            group.Freeze();
            return rigs[key]=[new("Body",-1,new(),group)];
        }
        return rigs[key]=BuildRig(species,ghost,merged,crystal,mechanical,look,null);
    }

    // Export-only plate samples must not populate or overwrite the shared rig cache.
    internal static Joint[] ReviewPlates(Species species,IReadOnlyDictionary<string,string> finish)=>
        BuildRig(species,false,false,false,true,default,finish);

    static Joint[] BuildRig(Species species,bool ghost,bool merged,bool crystal,bool mechanical,TameLook look,
            IReadOnlyDictionary<string,string>? finish){
        Batch MakeBatch()=>new(){spectral=ghost,animal=ghost || mechanical?null:species,basin=crystal,plateFinish=finish};
        var combined=MakeBatch();
        var edges=new CreatureEdges();
        List<Joint> joints=[];
        int Bone(string name,int parent,double x,double y,double z,Action<Batch> draw){
            edges.BeginBone();
            var batch=merged?combined:MakeBatch();
            batch.edges=edges;
            batch.joint=name;
            draw(batch);
            if(merged)return 0;
            joints.Add(new(name,parent,new(x/32,y/32,z/32),batch.Build().Terrain));
            return joints.Count-1;
        }
        const string black="#241A1B",coal="#39282A",cream="#FFE5BA",white="#FFF1D6",ivory="#DEC49F";
        if(species==Tyrannosaur && mechanical)CubeRig("Kilnback",Bone);
        else if(species==PlateBack && mechanical)CubeRig("Tidemark",Bone);
        else if(species==ThreeHorn && mechanical)CubeRig("Coppercrest",Bone);
        else if(species==LongNeck && mechanical)CubeRig("Skyreach",Bone);
        else if(species is Harpy or Lamia or Wolfkin or Arachne or Centaur or Stag or Goat or Panda or Lynx or Otter
            or >=Raccoon and <=Pachy)
            CubeRig(species+(crystal?"Basin":""),Bone,look);
        else if(species==Raptor)new Carver(species,crystal,Bone).Hunter(mechanical);
        else if(crystal || species>=CrestRunner)Sculpt(species,crystal,Bone,look);
        else if(species is Fox or Ferret or Squirrel or Rabbit){
            bool fox=species==Fox,ferret=species==Ferret,hare=species==Rabbit,squirrel=species==Squirrel;
            string fur=fox?"#D86221":ferret?"#694836":hare?"#B88F6C":"#AA4A20";
            string light=fox?"#FA9039":ferret?"#9D7550":hare?"#DDB28A":"#D96D2C";
            string shade=fox?"#AC3C19":ferret?"#432D29":hare?"#8A634A":"#75341E";
            string paws=hare?ivory:squirrel?shade:coal;
            double length=fox?22:ferret?19:hare?12:10,width=fox?11:ferret?6:hare?9:7;
            double belly=fox?8:ferret?3:hare?3:4,depth=fox?11:ferret?6:hare?9:7;
            double neck=length/2-1,chin=fox?12:ferret?5:hare?7:6,face=fox?13:ferret?8:hare?9:8;
            double half=face/2,eye=chin+face*.44;
            int body=Bone("Spine",-1,0,belly,0,b=>{
                b.C(fur,0,belly,0,width,depth,length);
                b.C(light,0,belly+depth-.25,-1,width-2,1.1,length-2);
                b.C(cream,0,belly-.48,1,width-2,1,length-3);
                b.C(cream,0,belly+.4,neck+1,width-2,depth-1,2);
                b.C(white,0,belly+2,neck+1.7,width*.53,depth*.7,1.4);
                b.C(shade,0,belly+.6,-length/2,width-1,depth-2,1);
                foreach(int s in new[]{-1,1}){
                    if(fox){
                        b.C(light,s*5.1,14,7,1.6,4,6);
                        b.C(cream,s*4.2,11,10,2.9,5.5,3);
                        b.C("#EA792A",s*6.31,14,8,1.12,2,4.75);
                        b.C(cream,s*5.81,12.8,8.3,1.65,2.55,4.5);
                    }
                }
            });
            double nose=neck+face*.455;
            int head=Bone("Head",body,0,chin+1,neck-1,b=>{
                b.C(fur,0,chin,neck,face,face*.79,face*.91);
                b.C(light,0,chin+face*.76,neck-.4,face-2,1.2,face*.77);
                b.C(cream,0,chin-.55,neck+.75,face-1,face*.28,face*.86);
                if(ferret)b.C(cream,0,chin+.5,nose-.94,face+.3,4.4,2);
                foreach(int s in new[]{-1,1}){
                    double ex=s*face*.29;
                    b.C(cream,s*half*.9,chin+.25,neck+.4,face*.25,face*.31,face*.82);
                    if(fox){
                        b.C(light,s*6.4,15,10.3,2.1,2.6,7.6);
                        b.C(white,s*6.65,13.9,9.5,2.3,2.2,8.6,11,-s*13,-s*21);
                        b.C(shade,s*6.35,18,9.8,1,2,5);
                    }
                    if(ferret)b.C(coal,ex,eye-1.6,nose-.06,3.5,3.35,.34);
                    b.C(black,ex,eye-1.25,nose-.03,fox?1.96:1.65,fox?2.6:2.12,.5);
                    b.C(white,ex-.24,eye+.19,nose+.23,.66,.66,.15);
                    b.C(fox?"#FFBB56":cream,ex,eye+1.82,nose-.08,fox?2.24:1.7,.54,.43);
                    b.C(shade,s*half,eye-.5,neck+face*.29,.18,1.68,face*.25);
                    if(fox){
                        b.C("#D47027",ex,eye-1,nose-.41,3.6,4.2,.9);
                        b.C("#6A2D1B",ex+s*.92,eye-.38,nose+.1,.72,1.38,.15);
                        b.C("#F98834",s*2,chin+face*.77,neck+2.1,2.4,1.2,4.2);
                        b.C("#F79B3D",s*1.6,chin+face*.78,neck-.9,1.75,1.18,2.5);
                        b.C(cream,s*4.8,chin+1.6,nose-.1,3.4,1.3,.82);
                    }
                    b.C(cream,s*half*.6,chin+.4,nose-.6,face*.33,face*.21,1.55);
                }
                double muzzle=fox?3.85:ferret?2.25:1.3;
                b.C(white,0,chin-.3,nose,face*.53,face*.29,muzzle*2);
                b.C(fox?light:cream,0,chin+face*.24,nose-.1,face*.38,1.25,muzzle*2);
                b.C(black,0,chin+.36,nose+muzzle-.04,face*.32,.46,.28);
                b.C(hare?"#BB7268":black,0,chin+face*.19,nose+muzzle,fox?3:1.95,fox?1.7:1.15,1.2);
            });
            foreach(int s in new[]{-1,1}){
                double ear=s*face*.32,baseY=chin+face*.75;
                Bone(s<0?"Ear L":"Ear R",head,ear,baseY,neck-1,b=>{
                    var edge=fox?coal:shade;
                    double w=fox?4.7:hare?2.8:2.5,h=fox?6.75:hare?9:3;
                    if(fox){
                        b.C(edge,ear,baseY-.61,neck-1,w,h*.88,3.25,-9,-s*15);
                        b.C(edge,ear+s*.87,baseY+h*.61,neck-1.52,3,2.88,2.36,-12,-s*15);
                        b.C(fur,ear,baseY,neck+.51,w-.68,h*.78,.9,-9,-s*15);
                        b.C(cream,ear,baseY+.25,neck+.98,2.34,3.76,.52,-9,-s*15);
                        return;
                    }
                    b.C(edge,ear,baseY,neck-1,w,h*.66,3);
                    b.C(edge,ear+s*.42,baseY+h*.63,neck-1,w-1,h*.31,2.5);
                    b.C(fur,ear,baseY+.2,neck+.3,w-.5,h*.63,.9);
                    b.C(hare?"#F19A92":cream,ear,baseY+.62,neck+.8,w-1.55,h*.47,.45);
                });
                foreach(int end in new[]{-1,1}){
                    bool rear=end<0;
                    double x=s*(width*.5-1),z=end*(length*.5-(fox?3:2)),w=fox?3.25:2.25;
                    string leg=(rear?"Hind":"Front")+(s<0?" L":" R");
                    int limb=Bone(leg,body,x,belly+1,rear?z-w*.53:z,b=>{
                        b.C(rear?shade:fur,x,belly*.5,z,w,belly*.59+depth*.38,w+1);
                        if(rear)b.C(fur,x+s*.38,belly*.74,z,w+1.15,depth*.72,w+(hare?4:2.8));
                        if(!rear)b.C(paws,x,.7,z,w-.35,belly*.68,w-.25);
                        if(fox){
                            b.C("#553027",x+s*1.38,3.6,z,.52,2.5,2.75);
                            b.C(fur,x+s*.65,6,z-.6,4,8.6,rear?6.83:5.73,rear?18:-15,-s*5);
                            b.C(light,x+s*1.08,12.4,z-.9,3,4.55,5.42,rear?-22:16,-s*11);
                        }
                    });
                    if(rear)limb=Bone("Fold "+leg,limb,x,belly*.57,z,b=>
                        b.C(paws,x,.7,z,w-.35,belly*.68,w-.25));
                    Bone("Sole "+leg,limb,x,fox?2:1.1,rear?z+.45:z+end*(fox?.63:1.07),b=>{
                        b.C(fox?black:paws,x,0,z+.75,w+.35,fox?2.5:1.5,w+1.25);
                        if(hare && rear)b.C(white,x,.12,z+1.9,w+.53,1.2,4.5);
                    });
                }
            }
            double root=-length*.5;
            int tail=Bone("Tail",body,0,belly+depth*.6,root,b=>{
                if(hare)b.C(white,0,7,root-1.2,4,4,4);
                if(fox){
                    b.C(shade,0,11,-13,5,6,6);
                    b.C(fur,0,9,-16,7,7,6);
                    b.C(light,0,15,-16,5,1.5,5);
                }
                if(ferret)b.C(shade,0,4,root-2,3.75,3,5);
                if(squirrel)b.C(fur,0,5,-6,5,6,5);
            });
            if(!hare){
                int plume=Bone("Tail 2",tail,0,fox?12:6,fox?-18:root-3,b=>{
                    if(fox){
                        b.C(fur,0,6,-21,8,8,8);b.C(light,0,13.5,-21,6,1.55,6);
                        b.C(shade,0,5.25,-21.5,6,1.65,6);
                        foreach(int sign in new[]{-1,1}){
                            b.C("#F27A29",sign*3.73,10.45,-21,1.05,2.96,6.2);
                            b.C(cream,sign*3.2,6.6,-24,1.32,4,2.55);
                        }
                    }
                    if(ferret)b.C(shade,0,2,root-6,3.25,3.5,5);
                    if(squirrel){
                        b.C(fur,0,8,-8,6,10,6);
                        b.C(light,0,9,-11,4,8,1.6);
                    }
                });
                Bone("Tail tip",plume,0,fox?9:squirrel?16:4,fox?-24:root-7,b=>{
                    if(fox){
                        b.C(ivory,0,5,-26,7,7,4);b.C(white,0,6.5,-26,7.1,6,4.15);
                        b.C(cream,0,5.15,-29,5,6,3);b.C(white,0,5,-31,3,4,2);
                    }
                    if(squirrel){b.C(light,0,16,-6,5,4,8);b.C(cream,0,14,-2,4,4,3);}
                    if(ferret)b.C(coal,0,1.4,root-10,2.65,2.8,4.5);
                });
            }
        }else if(species is Chicken or Duck){
            bool hen=species==Chicken;
            string wing=hen?ivory:"#746960",cap=hen?white:"#135B4B",gold="#FFAC2A",red="#D33421";
            int body=Bone("Spine",-1,0,5,0,b=>{
                b.C(hen?white:"#B1A590",0,4,0,10,8,13);
                b.C(hen?ivory:"#594C3D",0,5,-7,8,6,3);
                b.C(hen?white:coal,0,8,-8,6,hen?6:2,3);
                b.C(hen?cream:"#8F4427",0,5,6,9,7,4);
                b.C(white,0,11,5,7,2,6);
            });
            Bone("Head",body,0,11,5,b=>{
                b.C(cap,0,12,5.5,7,7,7);
                b.C(hen?cream:"#247A59",0,18.8,5.5,5.7,.6,5.7);
                b.C(gold,0,13.6,hen?10:10.8,hen?3:5,hen?2:1.4,hen?3:5);
                b.C("#CE6421",0,13.1,10,3,.6,3);
                if(hen){
                    b.C(red,0,18,5,2.5,3,6);b.C("#FA5137",0,20,5,2.1,2,2.3);b.C(red,0,10,9,2.3,3.3,2);
                }
                foreach(int s in new[]{-1,1}){
                    b.C(black,s*3,15,8.35,1.4,1.8,1.7);
                    b.C("#FFFBF1",s*3,16,9.24,.56,.56,.25);
                }
            });
            foreach(int s in new[]{-1,1}){
                Bone(s<0?"Wing L":"Wing R",body,s*5,10,2,b=>{
                    b.C(wing,s*5,6,-1,3,5,10);
                    b.C(hen?white:"#34496A",s*6.32,7,-2,.8,2,5);
                    b.C(cream,s*5,6,-5,2,1,5);
                    if(hen)for(int feather=0;feather<4;feather++)
                        b.C(feather%2==0?cream:ivory,s*5.6,3.3+feather*.42,-5+2.5*feather,1.45,3.25,2.25);
                });
                string leg=s<0?"Front L":"Front R";
                int limb=Bone(leg,body,s*2.5,5,0,b=>b.C(gold,s*2.5,0,0,1,5,1));
                Bone("Sole "+leg,limb,s*2.5,.6,.36,b=>b.C("#F58722",s*2.5,0,1,3,1,4));
            }
        }else{
            Bone("Shell",-1,0,3,0,b=>{
                b.C("#9F291C",0,2,0,13,4,9);b.C("#E0522B",0,4,0,12,3,8);
                b.C("#FF8A41",0,6.8,0,9,.64,6);b.C(cream,0,2,4,10,2,2);
                foreach(int s in new[]{-1,1}){
                    b.C("#F16A33",s*3.6,6,3,2,3,2);b.C(black,s*3.6,8,3.4,2.45,2,2);
                    b.C(white,s*3.6,9,4.5,.85,.85,.25);
                }
            });
            foreach(int s in new[]{-1,1}){
                Bone(s<0?"Front L":"Front R",0,s*5,4,0,b=>{
                    for(int i=-1;i<2;i++){
                        b.C("#AD3222",s*7,2,i*3,5,2,1.4);b.C("#F97140",s*9,0,i*3,1.5,3,1.4);
                    }
                });
                Bone(s<0?"Claw L":"Claw R",0,s*5,4,3,b=>{
                    b.C("#CF3821",s*7,3,5,2,3,5);b.C("#F3592B",s*8,4,7,5,4,4);
                    b.C("#FC9852",s*8,7.1,8,4,1,4);b.C("#FF8051",s*8,4,9,4,1,4);
                });
            }
        }
        if(merged)joints.Add(new("Body",-1,new(),combined.Build().Terrain));
        // Use a single bind-pose measurement for the whole animal, so the
        // Joints, distant mesh, rendering and gameplay use the full-grown height.
        if(species>=CrestRunner || crystal)FitAdultHeight(joints,Wildlife.FormOf(species,crystal).Height);
        return joints.ToArray();
    }

    static void FitAdultHeight(List<Joint> joints,double height){
        double rise=joints.Max(j=>j.Mesh.Bounds.Y+j.Mesh.Bounds.SizeY);
        double sole=joints.Min(j=>j.Mesh.Bounds.Y);
        double size=height/(rise-sole);
        var scale=new MatrixTransform3D(new Matrix3D(size,0,0,0,0,size,0,0,0,0,size,0,0,-sole*size,0,1));
        scale.Freeze();
        for(int i=0;i<joints.Count;i++){
            var j=joints[i];
            var model=new Model3DGroup{Transform=scale,Children={j.Mesh}};
            model.Freeze();
            joints[i]=j with {Mesh=model,Pivot=scale.Transform(j.Pivot)};
        }
    }

    sealed partial class Batch
    {
        public bool spectral;
        internal IReadOnlyDictionary<string,string>? plateFinish;
        internal CreatureEdges? edges;
        // Cuboids are rotated only while building the cached mesh. Keep face
        // normals and pivots in the same space as the vertices for animation.
        static readonly Dictionary<string,string[]> tones=[];
        string Surface(string hex)=>!spectral?hex:int.Parse(hex.AsSpan(1,2),System.Globalization.NumberStyles.HexNumber) switch{
            <80=>"#1766A2",<160=>"#22B7E3",<225=>"#51E7FF",_=>"#B8FFFF"};
        static string[] Shades(string hex){
            if(tones.TryGetValue(hex,out var ready))return ready;
            int c=Convert.ToInt32(hex[1..],16);
            string Tint(int face)=>$"#{Shade((uint)c,face):X6}";
            return tones[hex]=[Tint(0),Tint(1),Tint(2),Tint(3),hex,Tint(5)];
        }
        static uint Shade(uint colour,int face){
            double f=face switch{0=>1.15,1=>.57,2 or 3=>.83,4=>1,_=>.73};
            uint Channel(int shift)=>(uint)Math.Min(255,Math.Round(((colour>>shift)&255)*f));
            return Channel(16)<<16|Channel(8)<<8|Channel(0);
        }
        public void C(string hex,double x,double y,double z,double w,double h,double d,double pitch=0,double roll=0,
                double yaw=0,Dictionary<int,FacePaint>? art=null){
            if(plateFinish!=null && plateFinish.TryGetValue(hex,out var enamel))hex=enamel;
            hex=Surface(hex);
            var tone=hex[0]=='#'?Shades(hex):null;
            var pivot=new Point3D(x/32,(y+h*.5)/32,z/32);
            var m=Matrix3D.Identity;
            if(pitch!=0)m.RotateAt(new(new(1,0,0),pitch),pivot);
            if(roll!=0)m.RotateAt(new(new(0,0,1),roll),pivot);
            if(yaw!=0)m.RotateAt(new(new(0,1,0),yaw),pivot);
            edges?.Seat(m,ref x,ref y,ref z,ref w,ref h,ref d);
            hideTexture=true;
            for(int face=0;face<6;face++){
                Quad(tone?[face]??hex,face,(x-w/2)/32,y/32,(z-d/2)/32,w/32,h/32,d/32);
                var mesh=meshes[(tone==null?hex:"palette",light)];
                if(tone!=null && (animal!=null || stag || fabric))Map(mesh,face,hex,w,h,d,art?.GetValueOrDefault(face));
                if(m.IsIdentity)continue;
                for(int i=mesh.Positions.Count-4;i<mesh.Positions.Count;i++){
                    mesh.Positions[i]=m.Transform(mesh.Positions[i]);
                    mesh.Normals[i]=m.Transform(mesh.Normals[i]);
                }
            }
        }
    }

    sealed partial class Puppet
    {
        public readonly ModelVisual3D Root=new();
        public readonly bool Ghost,Merged;
        public readonly Species Kind;
        public readonly CoatPair Palette;
        public readonly TameLook Look;
        readonly bool lowNeck;
        readonly Joint[] rig;
        readonly MatrixTransform3D[] pose;
        readonly MatrixTransform3D world=new();
        readonly AdultShape shape;
        public readonly bool Juvenile;
        public Puppet(Species species,bool ghost=false,bool merged=false,bool crystal=false,bool mechanical=false,
                CoatPair palette=default,TameLook look=default,Animal? individual=null){
            Juvenile=individual?.Young==true;
            shape=individual==null?default:AdultShape.For(individual);
            Palette=palette;Look=look;
            lowNeck=mechanical && species is PlateBack or ThreeHorn;
            Kind=species;Ghost=ghost;Merged=merged;Root.Transform=world;
            rig=Rig(species,ghost,merged,crystal,mechanical,palette,look);pose=new MatrixTransform3D[rig.Length];
            var tree=new ModelVisual3D[rig.Length];
            for(int i=0;i<rig.Length;i++){
                var joint=rig[i];
                pose[i]=new();
                if(!Juvenile && !ghost && TameLook.Supported(species)){
                    if(joint.Name=="Chest L")chestL=i;
                    if(joint.Name=="Chest R")chestR=i;
                }
                tree[i]=new(){Content=shape.Fit(joint.Name,joint.Pivot,joint.Mesh),Transform=pose[i]};
                (joint.Parent<0?Root:tree[joint.Parent]).Children.Add(tree[i]);
            }
        }
        readonly int chestL=-1,chestR=-1;
        bool airborne;
        double landed=double.NegativeInfinity;
        void SetPair(CreatureMove move,double cycle){
            if(chestL<0 || chestR<0)return;
            var matrix=Matrix3D.Identity;
            matrix.Translate(AdultShape.Motion(move,cycle));
            if(pose[chestL].Matrix==matrix)return;
            pose[chestL].Matrix=pose[chestR].Matrix=matrix;
        }
        public void WalkPose(double cycle){
            for(int i=0;i<rig.Length;i++)
                RotateJoint(i,CreatureMotion.Turn(Kind,CreatureMove.Walk,rig[i].Name,i,cycle));
            SetPair(CreatureMove.Walk,cycle);
        }
        void RotateJoint(int i,(double Pitch,double Yaw,double Roll) turn){
            var tilt=JointMatrix(rig[i],turn);
            if(tilt!=pose[i].Matrix)pose[i].Matrix=tilt;
        }
        System.Numerics.Vector3 point;
        double frame=-1,heading,gait,burrow,spread;
        public bool Folding=>spread>0;
        public void Update(Animal a,double t,bool near,Valley? obstacles=null){
            var m=Matrix3D.Identity;
            var rest=!Merged && !Ghost && a.Mode==Behaviour.Sit && !a.Falling && !a.Swimming && !a.Walking && !a.Gliding && a.Burrow<=0
                ?Sitting(rig,Kind):null;
            if(rest!=null)m.Translate(new(0,-rest.Floor,0));
            double scale=a.Young?Wildlife.YoungScale:shape.Scale;
            if(scale!=1)m.Scale(new(scale,scale,scale));
            double phase=t+(a.Id%21),sway=Math.Sin(phase*2);
            bool fold=obstacles!=null && a.Gliding && WingObstructed(obstacles,a);
            bool feathered=Wildlife.HasPrimaries(Kind);
            if((IsDragon(Kind) || Kind==Harpy || feathered) && !Ghost){
                var dt=frame<0?0:Math.Max(0,t-frame);
                spread=Math.Clamp(spread+dt*(a.Gliding && !fold?3.2:-2.7),0,1);
            }
            if(Ghost){
                var cell=a.Stand!.Value;
                double size=Math.Min(.62,1.05/a.Form.Height);
                m.Scale(new(size,size,size));m.Rotate(new(new(0,1,0),t*45+38));
                m.Translate(new(cell.X+.5,cell.Y+1.35+.04*sway,cell.Z+.5));
            }else{
                double blend=frame<0 || frame==t || System.Numerics.Vector3.DistanceSquared(point,a.Feet)>4 ? 1 :
                    1-Math.Exp(-16*(t-frame));
                frame=t;
                heading+=Math.IEEERemainder(a.Heading-heading,Math.Tau)*blend;
                point=System.Numerics.Vector3.Lerp(point,a.Feet,(float)blend);
                gait+=(a.Stride-gait)*blend;
                burrow+=(a.Burrow-burrow)*blend;
                m.Rotate(new(new(0,1,0),heading*180/Math.PI));
                double hop=Kind is Rabbit or Compy or MothMouse && a.Walking?.105*Math.Abs(Math.Sin(gait)):0;
                double lift=a.Swimming?.025*sway:hop;
                m.Translate(new(point.X,point.Y+lift-burrow*(a.Form.Height+.28),point.Z));
            }
            // Setting an unchanged dependency property still allocates a boxed
            // matrix for each stationary animal on every visual update.
            if(world.Matrix!=m)world.Matrix=m;
            if(!near)return;
            CreatureMove? shared=Ghost || a.Burrow>0?null:a.Gliding?CreatureMove.Fly:
                rest!=null?CreatureMove.Sit:a.Walking?CreatureMove.Walk:null;
            double cycle=shared is CreatureMove move ? (move==CreatureMove.Walk?gait/Math.Tau:phase/CreatureMotion.Span(Kind,move)):0;
            double step=a.Burrow>0?Math.Sin(t*26)*34:a.Walking?Math.Sin(gait)*24:a.Swimming?Math.Sin(t*5)*12:0;
            bool sit=rest!=null;
            var temper=a.Temper;
            bool alert=!Ghost && a.Response!=Reaction.None;
            if(IsDragon(Kind))Express(a,t,sit);
            double wag=temper==Temperament.Playful?1.48:temper==Temperament.Timid?.56:1;
            if(chestL>=0){
                if(airborne && !a.Falling)landed=t;
                airborne=a.Falling;
                if(sit || a.Swimming || airborne)landed=double.NegativeInfinity;
                // World falls have arbitrary duration. Start the authored
                // landing pulse at contact, not on a timer after takeoff.
                double jump=.755+(t-landed)/CreatureMotion.Span(Kind,CreatureMove.Jump);
                if(jump<1)SetPair(CreatureMove.Jump,jump);
                else SetPair(airborne && !a.Gliding?CreatureMove.Idle:shared??CreatureMove.Idle,cycle);
            }
            for(int i=0;i<rig.Length;i++){
                if(i==chestL || i==chestR)continue;
                var j=rig[i];
                if(!Ghost && !sit && Kind==Harpy && CreatureMotion.HarpyFeather(j.Name)){
                    double ground=a.Walking?gait/Math.Tau:phase/CreatureMotion.Span(Kind,CreatureMove.Idle);
                    RotateJoint(i,CreatureMotion.HarpyWing(j.Name,ground,phase/CreatureMotion.Span(Kind,CreatureMove.Fly),spread,a.Walking));
                    continue;
                }
                if(fold && !IsDragon(Kind) && j.Name is "Wing L" or "Wing R"){
                    RotateJoint(i,default);
                    continue;
                }
                if(gesture is {} act && (j.Name is "Head" or "Jaw" or "Neck" or "Fin L" or "Fin R" or "Wing L" or "Wing R" ||
                        j.Name.StartsWith("Plume ",StringComparison.Ordinal))){
                    RotateJoint(i,DragonMoods.Gesture(act,j.Name,(t-began)/DragonMoods.Seconds(act),ShapeOf(Kind)));
                    continue;
                }
                if(feathered && (spread>0 || a.Gliding)){
                    RotateJoint(i,CreatureMotion.BirdFlight(j.Name,i,phase/CreatureMotion.Span(Kind,CreatureMove.Fly),Kind==Flamingo,spread));
                    continue;
                }
                bool fan=IsDragon(Kind) && (spread>0 || a.Gliding) && j.Name is "Wing L" or "Wing R" or "Sail L" or "Sail R" or "Web L" or "Web R";
                if(fan || shared.HasValue && !(alert && j.Name is "Head" or "Ear L" or "Ear R" or "Fin L" or "Fin R")){
                    var turn=fan?CreatureMotion.DrakeFlight(j.Name,i,phase/CreatureMotion.Span(Kind,CreatureMove.Fly),spread)
                        :rest!=null?rest.Turn(i,cycle):CreatureMotion.Turn(Kind,shared.GetValueOrDefault(),j.Name,i,cycle);
                    RotateJoint(i,turn);
                    continue;
                }
                double angle=j.Name switch{
                    "Head" when alert=>sway*2.4,
                    "Head"=>sway*6+Math.Pow(Math.Max(0,Math.Sin(phase*.93)),18)*19,
                    var part when part.StartsWith("Plume")=>6*wag*Math.Sin(phase*3-i*.6),
                    "Ear L" or "Ear R" when a.Response==Reaction.Flee=>-47,
                    "Ear L" or "Ear R" when a.Response==Reaction.Interested=>14+5*Math.Sin(phase*6+i),
                    "Ear L" or "Ear R" when alert=>temper==Temperament.Timid?-37:9+sway*4,
                    "Ear L" or "Ear R"=>Math.Pow(Math.Max(0,Math.Sin(phase*3+i*.12)),14)*-16,
                    "Tail" or "Tail 2" or "Tail tip"=>9*wag*Math.Sin(phase*3-i*.6),
                    "Wing L" or "Wing R"=>step*.35,
                    "Claw L" or "Claw R"=>sway*16,
                    "Front L"=>step,"Front R"=>-step,
                    "Mid L"=>-step,"Mid R"=>step,
                    "Arm L"=>step*.46,"Arm R"=>-step*.46,
                    "Outer L" or "Inner R"=>step*.46,"Outer R" or "Inner L"=>-step*.46,
                    "Elbow L"=>Math.Max(0,step)*.45,"Elbow R"=>Math.Max(0,-step)*.45,
                    var part when part.StartsWith("Coil")=>Math.Sin((a.Walking?gait:phase)*1.7-i*.61)*(a.Walking?8:2),
                    "Knee L"=>Math.Max(0,step)*.78,"Knee R"=>Math.Max(0,-step)*.78,
                    "Hock L"=>step*.5,"Hock R"=>-step*.5,
                    "Jaw" when IsDragon(Kind)=>1+2*(sway+1)+11*Math.Pow(Math.Max(0,Math.Sin(phase*.74)),14),
                    "Jaw" when lowNeck=>2+2*Math.Sin(phase*2.7),
                    "Jaw"=>6+6*Math.Sin(phase*2.7),
                    var part when part.StartsWith("Collar ")=>.92*Math.Sin(phase*.83-i*.39),
                    "Neck" when lowNeck=>-5+3*Math.Sin(phase*.84),
                    "Neck"=>Math.Sin(phase*.84)*5+(a.Walking?0:Math.Pow(Math.Max(0,Math.Sin(phase*.65)),6)*14),
                    "Fin L" or "Fin R" when IsDragon(Kind)=>4*sway+(alert?-18:8*Math.Pow(Math.Max(0,Math.Sin(phase*1.6+i*.19)),12)),
                    "Fin L" or "Fin R"=>Math.Sin(phase*3+i)*9,
                    "Hind L"=>sit?62:-step,"Hind R"=>sit?62:step,
                    _=>0
                };
                var tr=Matrix3D.Identity;
                if(angle!=0)tr.RotateAt(new(j.Name is "Head" or "Tail" or "Tail 2" or "Tail tip" || j.Name.StartsWith("Plume") || j.Name.StartsWith("Coil")?new(0,1,0):new(1,0,0),angle),j.Pivot);
                if(j.Name is "Wing L" or "Wing R" && !a.Gliding && (IsDragon(Kind) || Kind is Harpy or SkyBeak or MothMouse)){
                    double flutter=Kind==MothMouse?Math.Sin(phase*12)*18:sway*4;
                    tr.RotateAt(new(new(0,0,1),(j.Name=="Wing L"?-1:1)*flutter),j.Pivot);
                }
                if(!Ghost && j.Name=="Head"){
                    double nose=a.Burrow>0?17+9*Math.Sin(t*20):
                        a.Swimming?4*sway:!a.Walking && !sit?
                        (Kind is Chicken or Duck?34:lowNeck?7:14)*Math.Pow(Math.Max(0,Math.Sin(phase*1.7)),10):0;
                    if(a.Response==Reaction.Interested){
                        // Two brief sniffs, separated by a pause. Only the near
                        // rig moves. Neither the hit box nor the foot plane shifts.
                        double sniff=Math.Pow(Math.Max(0,Math.Sin(phase*3.5)),3);
                        nose=-8+sniff*(6+5*Math.Sin(phase*19));
                    }else if(a.Response is Reaction.Alert or Reaction.Flee){
                        nose=a.Response==Reaction.Alert?-14:5;
                    }else if(alert){
                        nose=temper==Temperament.Timid?8:-6;
                        if(temper is Temperament.Curious or Temperament.Playful)
                            tr.RotateAt(new(new(0,0,1),Math.Sin(phase*1.5)*(a.Walking?4:13)),j.Pivot);
                    }
                    if(nose!=0)tr.RotateAt(new(new(1,0,0),nose),j.Pivot);
                }
                if(a.Burrow>0 && j.Name=="Spine"){
                    double dig=Math.Sin(Math.PI*burrow);
                    tr.RotateAt(new(new(1,0,0),dig*22),j.Pivot);
                }
                if(tr!=pose[i].Matrix)pose[i].Matrix=tr;
            }
        }
    }

    readonly ModelVisual3D fauna=new();
    readonly Dictionary<long,Puppet> visibleAnimals=[];
    readonly HashSet<long> inView=[];
    readonly List<(float Range,int Order,Animal Actor,bool Ghost,bool Merged,TameLook Look,bool Unseen,bool Wrong)> unbuilt=[];
    readonly List<(float Range,int Order,Animal Actor,double Margin)> ahead=[];
    readonly List<(float Range,int Order,Animal Actor,bool Ghost,bool Merged,TameLook Look)> cold=[];
    internal int VisibleCount=>visibleAnimals.Count;
    internal int VisualBuilds {get;private set;}
    internal int WaitingPuppets {get;private set;}
    internal int UnseenPuppets {get;private set;}
    internal (Species Kind,bool Ghost,bool Merged,CoatPair Palette,TameLook Look,bool Juvenile)? PuppetOf(long id)=>
        visibleAnimals.TryGetValue(id,out var m)?(m.Kind,m.Ghost,m.Merged,m.Palette,m.Look,m.Juvenile):null;
    // Budgets in milliseconds spread puppet builds over calls, at least one a call. No puppet or one of the other form
    // goes first, then the rest, each nearest first. The crowd budget applies while the next has no puppet. No budget builds all.
    public void ShowAnimals(ExplorerState p,double t,WorkshopWindow? owner=null,double budget=double.PositiveInfinity,double crowd=0){
        if(owner!=null)ShowNeighbours(p,t);
        AdvanceFalls(p.Feet,t);
        inView.Clear();unbuilt.Clear();ahead.Clear();cold.Clear();
        var eye=p.Eye();
        var obstacles=owner?.WingCollision==true?land:null;
        long probe=Probe.Begin();
        foreach(var a in land.Animals.Nearby){
            if(!a.Out && a.Mode!=Behaviour.Display)continue;
            var point=a.Stand?.Centre??a.Centre;
            var d=point-CameraEye;
            float range=(point-eye).LengthSquared();
            double margin=a.Stand!=null?2:Math.Max(1.5,a.Form.Height*1.88);
            if(range>(28+margin)*(28+margin) || leftPlane.X*d.X+leftPlane.Y*d.Y+leftPlane.Z*d.Z< -margin ||
               rightPlane.X*d.X+rightPlane.Y*d.Y+rightPlane.Z*d.Z< -margin){
                // Out of view but within twice the draw range: its rig may be prepared below.
                if(budget<double.PositiveInfinity && range<=4*(28+margin)*(28+margin))ahead.Add((range,ahead.Count,a,margin));
                continue;
            }
            visibleAnimals.TryGetValue(a.Id,out var model);
            // A short overlap between the two detail ranges keeps each visual
            // tree alive when either the camera or the animal rocks across the
            // boundary. Finish the landing fold before freezing a distant rig.
            double limit=Math.Max(10,margin*Math.Sqrt(2));
            if(model!=null)limit+=model.Merged?-.75:.75;
            bool ghost=a.Mode==Behaviour.Display;
            bool merged=range>limit*limit && !a.Gliding && model?.Folding!=true;
            var look=owner?.LookFor(a)??default;
            inView.Add(a.Id);
            if(model==null || model.Look!=look || model.Ghost!=ghost || model.Kind!=a.Kind || model.Merged!=merged ||
                    model.Palette!=a.Coat || model.Juvenile!=a.Young)
                unbuilt.Add((range,unbuilt.Count,a,ghost,merged,look,model==null,model==null || model.Ghost!=ghost));
            else Pose(model,a);
        }
        Probe.End("animals pose",probe);
        probe=Probe.Begin();
        // Under a budget an animal with no puppet is invisible and a puppet of the other form holds its
        // last pose, so both go ahead of one that only needs a new puppet. Each group is nearest first.
        if(budget<double.PositiveInfinity)unbuilt.Sort((x,y)=>x.Wrong!=y.Wrong?(x.Wrong?-1:1):
            x.Range!=y.Range?x.Range.CompareTo(y.Range):x.Order-y.Order);
        long began=System.Diagnostics.Stopwatch.GetTimestamp();
        bool spent=false;
        double most=Math.Max(budget,crowd);
        WaitingPuppets=UnseenPuppets=0;
        for(int i=0;i<unbuilt.Count;i++){
            var (_,_,a,ghost,merged,look,_,_)=unbuilt[i];
            visibleAnimals.TryGetValue(a.Id,out var model);
            if(spent){
                // A waiting animal keeps its old puppet on screen and in step. A puppet of
                // the other form, live or hologram, cannot follow it and holds its last pose.
                WaitingPuppets++;
                if(model==null)UnseenPuppets++;
                if(model?.Ghost==ghost)Pose(model,a);
                continue;
            }
            VisualBuilds++;
            if(model!=null)fauna.Children.Remove(model.Root);
            visibleAnimals[a.Id]=model=new(a.Kind,ghost,merged,a.Mutated,palette:a.Coat,look:look,individual:a);
            fauna.Children.Add(model.Root);
            Pose(model,a);
            // The larger crowd budget holds only while the next animal to build has no puppet.
            spent=System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds>=(i+1<unbuilt.Count && unbuilt[i+1].Unseen?most:budget);
        }
        Probe.End("animals build",probe);
        void Pose(Puppet model,Animal a){
            model.Update(a,t,!model.Merged,obstacles);
            if(!model.Ghost)model.Shade(AnimalLight(a.Centre));
        }
        foreach(var (id,puppet) in visibleAnimals){
            if(inView.Contains(id))continue;
            fauna.Children.Remove(puppet.Root);visibleAnimals.Remove(id);
        }
        ShowRipples(t);
        if(budget<double.PositiveInfinity && !spent){
            // Spare budget prepares rigs for animals about to come into view, nearest
            // first, so their first frame there costs no rig build.
            probe=Probe.Begin();
            foreach(var (range,order,a,margin) in ahead){
                if(System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds>=budget)break;
                bool ghost=a.Mode==Behaviour.Display;
                CoatPair coat=ghost?CoatPalette.Original:a.Coat;
                // Preparing a family variant could push another out of the limited queue.
                if(Family(coat,default))continue;
                var look=owner?.LookFor(a)??default;
                if(Family(coat,look))continue;
                double limit=Math.Max(10,margin*Math.Sqrt(2));
                bool merged=range>limit*limit && !a.Gliding;
                // Only a rig not yet cached is kept, so a call with every rig cached sorts nothing.
                if(!RigCached(a.Kind,ghost,merged,a.Mutated,false,a.Coat,look))cold.Add((range,order,a,ghost,merged,look));
            }
            cold.Sort((x,y)=>x.Range!=y.Range?x.Range.CompareTo(y.Range):x.Order-y.Order);
            foreach(var (_,_,a,ghost,merged,look) in cold){
                if(System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds>=budget)break;
                Rig(a.Kind,ghost,merged,a.Mutated,palette:a.Coat,look:look);
            }
            Probe.End("animals ahead",probe);
        }
    }
    public static Viewport3D Portrait(Species kind,double width,double height,double angle=32,bool crystal=false,bool mechanical=false,
            CoatPair palette=default,AxisAngleRotation3D? spin=null,TameLook look=default){
        var mesh=Rig(kind,false,true,crystal,mechanical,palette,look)[0].Mesh;
        var bounds=mesh.Bounds;
        var viewport=new Viewport3D{Width=width,Height=height,IsHitTestVisible=false};
        var dir=new Vector3D(-Math.Sin(angle*Math.PI/180),-.22,-Math.Cos(angle*Math.PI/180));
        var middle=bounds.Location+new Vector3D(bounds.SizeX,bounds.SizeY,bounds.SizeZ)*.5;
        double span=Math.Abs(dir.Z)*bounds.SizeX+Math.Abs(dir.X)*bounds.SizeZ;
        double rise=bounds.SizeY+.22*(Math.Abs(dir.X)*bounds.SizeX+Math.Abs(dir.Z)*bounds.SizeZ);
        if(spin!=null){
            span=Math.Sqrt(bounds.SizeX*bounds.SizeX+bounds.SizeZ*bounds.SizeZ);
            rise=bounds.SizeY+.22*span;
        }
        viewport.Camera=new OrthographicCamera(middle-dir*Math.Max(12,bounds.SizeZ+bounds.SizeX),dir,new(0,1,0),1.08*Math.Max(span,rise*width/height));
        Light(viewport);var figure=new ModelVisual3D{Content=mesh};
        if(spin!=null)figure.Transform=new RotateTransform3D(spin,middle);
        viewport.Children.Add(figure);
        return viewport;
    }
}
