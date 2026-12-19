using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Species;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    internal static Model3D CoatStudy(bool markings,IEnumerable<(string Part,string Hue,double X,double Y,double Z,
            double W,double H,double D,double Pitch,double Roll,double Yaw)> parts){
        var batch=new Batch{stag=markings};
        foreach(var p in parts){
            batch.joint=p.Part;
            batch.C(p.Hue,p.X,p.Y,p.Z,p.W,p.H,p.D,p.Pitch,p.Roll,p.Yaw);
        }
        return batch.Build().Terrain;
    }

    // Only textured cuboids use this atlas. It is baked once with each shared rig.
    // Use bind-space coordinates so a stripe crosses overlapping parts and stays
    // fixed during a turn. Merged and jointed rigs get the same coat.
    sealed partial class Batch
    {
        internal Species? animal;
        internal bool basin,stag,fabric;
        internal string joint="";
        readonly List<Patch> patches=[];
        readonly record struct Patch(Faces Mesh,int First,int Face,uint Colour,string Bone,int X,int Y,int W,int H,FacePaint? Art);
        const int pageWidth=256;
        int penX,penY,lineHeight;

        void Map(Faces mesh,int face,string colour,double w,double h,double d,FacePaint? art=null){
            double scale=animal is Fox or Ferret or Squirrel or Rabbit or Duck or Chicken?1.45:.87;
            int Pixels(double length)=>Math.Clamp((int)Math.Round(length*scale),1,38);
            int wide=Pixels(face is 2 or 3?d:w),high=Pixels(face<2?d:h);
            if(art!=null){
                high=art.Rows.Length;
                wide=high>0?art.Rows[0].Length:0;
                if(wide is <1 or >96 || high>96 || art.Inks.Length is <1 or >10 ||
                   art.Rows.Any(row=>row.Length!=wide || row.Any(c=>(uint)(c-'0')>=art.Inks.Length)))
                    throw new System.IO.InvalidDataException($"Invalid coat on {joint}, face {face}");
            }
            if(penX+wide+2>pageWidth){penX=0;penY+=lineHeight;lineHeight=0;}
            patches.Add(new(mesh,mesh.Positions.Count-4,face,Convert.ToUInt32(colour[1..],16),joint,penX+1,penY+1,wide,high,art));
            penX+=wide+2;lineHeight=Math.Max(lineHeight,high+2);
        }

        // Keep just the bind-space samples, never the mutable geometry builder.
        readonly record struct SurfaceSample(Point3D Origin,Vector3D Du,Vector3D Dv,
            int Face,uint Pigment,string Bone,int X,int Y,int W,int H,FacePaint? Art);
        sealed record CoatPlan(Species Kind,bool Basin,bool Fabric,int Width,int Rows,SurfaceSample[] Samples);
        static readonly ConditionalWeakTable<Material,CoatPlan> plans=new();

        internal static Model3D Recoat(Model3D original,CoatPair palette){
            // Each joint has at most one coat atlas, sometimes split across
            // several geometry nodes. Leave emissive and fixed materials alone.
            Material? replacement=null;
            Model3D Visit(Model3D model){
                if(model is GeometryModel3D part && plans.TryGetValue(part.Material,out var plan)){
                    replacement??=new Batch{animal=plan.Kind,basin=plan.Basin,fabric=plan.Fabric}
                        .Bake(plan.Width,plan.Rows,plan.Samples,palette);
                    return new GeometryModel3D(part.Geometry,replacement){Transform=part.Transform,BackMaterial=part.BackMaterial};
                }
                if(model is not Model3DGroup group)return model;
                var copy=new Model3DGroup{Transform=group.Transform};
                foreach(var child in group.Children)copy.Children.Add(Visit(child));
                return replacement==null?group:copy;
            }
            var result=Visit(original);
            if(!result.IsFrozen)result.Freeze();
            return result;
        }

        Material Coat(){
            int rows=penY+lineHeight;
            int width=penY==0?penX:pageWidth;
            var samples=new SurfaceSample[patches.Count];
            int index=0;
            bool variable=false;
            foreach(var patch in patches){
                var mesh=patch.Mesh;
                int offset=patch.First;
                double l=(patch.X+.09)/width,r=(patch.X+patch.W-.09)/width;
                double t=(patch.Y+.09)/rows,b=(patch.Y+patch.H-.09)/rows;
                var uv=mesh.TextureCoordinates;
                uv[offset]=new(l,b);uv[offset+1]=new(r,b);uv[offset+2]=new(r,t);uv[offset+3]=new(l,t);
                var origin=mesh.Positions[offset+3];
                var du=(mesh.Positions[offset+2]-origin)/patch.W;
                var dv=(mesh.Positions[offset]-origin)/patch.H;
                samples[index++]=new(origin,du,dv,patch.Face,patch.Colour,patch.Bone,patch.X,patch.Y,patch.W,patch.H,patch.Art);
                if(!variable && animal is Species kind)
                    variable=CoatColours.Variable(kind,basin,patch.Colour) ||
                        patch.Art?.Inks.Any(c=>CoatColours.Variable(kind,basin,c))==true;
            }
            var material=Bake(width,rows,samples,CoatPalette.Original);
            if(variable && animal is Species species)plans.Add(material,new(species,basin,fabric,width,rows,samples));
            return material;
        }

        Material Bake(int width,int rows,SurfaceSample[] samples,CoatPair palette){
            var pixels=new uint[rows*width];
            // Reuse the scratch palette across faces, including on a coat change.
            Span<uint> ink=stackalloc uint[10];
            uint Dye(uint c)=>animal is Species kind?CoatColours.Dye(kind,basin,c,palette):c;
            foreach(ref readonly var patch in samples.AsSpan()){
                if(patch.Art is {} art){
                    for(int i=0;i<art.Inks.Length;i++)ink[i]=Shade(Dye(art.Inks[i]),patch.Face);
                }else ink[0]=Shade(Dye(patch.Pigment),patch.Face);
                for(int y=0;y<patch.H;y++){
                    int start=(y+patch.Y)*width+patch.X;
                    for(int x=0;x<patch.W;x++){
                        var p=patch.Origin+patch.Du*(x+.5)+patch.Dv*(y+.5);
                        int index=patch.Art==null?0:patch.Art.Rows[y][x]-'0';
                        pixels[start+x]=Mark(patch,ink[index],(int)Math.Round(Math.Abs(p.X)*32),(int)Math.Round(p.Y*32),(int)Math.Round(p.Z*32));
                    }
                    pixels[start-1]=pixels[start];pixels[start+patch.W]=pixels[start+patch.W-1];
                }
                int first=patch.Y*width+patch.X-1,last=first+(patch.H-1)*width;
                Array.Copy(pixels,first,pixels,first-width,patch.W+2);
                Array.Copy(pixels,last,pixels,last+width,patch.W+2);
            }
            // WPF still filters a texture on a 3D face. Expand texels in the cached
            // bitmap to preserve the hard edge on small eyes and spots in close-ups.
            int factor=stag?5:animal is Fox or Rabbit or Squirrel or Ferret?3:2;
            int stride=width*factor;
            var expanded=new uint[rows*factor*stride];
            for(int y=0;y<rows;y++){
                int start=y*factor*stride;
                for(int x=0;x<width;x++)Array.Fill(expanded,pixels[y*width+x],start+x*factor,factor);
                for(int j=1;j<factor;j++)Array.Copy(expanded,start,expanded,start+j*stride,stride);
            }
            var image=BitmapSource.Create(stride,rows*factor,96,96,PixelFormats.Bgra32,null,expanded,stride*4);
            var brush=new ImageBrush(image){ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1),
                ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,stride,rows*factor)};
            RenderOptions.SetBitmapScalingMode(brush,BitmapScalingMode.NearestNeighbor);
            return new DiffuseMaterial(brush);
        }

        static uint Mix(uint a,uint b,double f){
            int Channel(int shift)=>(int)(((a>>shift)&255)*(1-f)+((b>>shift)&255)*f);
            return (uint)(Channel(16)<<16|Channel(8)<<8|Channel(0));
        }
        uint Mark(in SurfaceSample p,uint col,int x,int y,int z){
            int noise=unchecked(x*6971+y*3779+z*7333+x*y*223+y*z*151);
            int fleck=(noise^(noise>>4))&15;
            double tone=1+(fleck-7.5)*.011;
            bool side=p.Face is 2 or 3;
            string bone=p.Bone;
            int row=(z+256);
            if(fabric){
                tone=1+(fleck-7.5)*.006;
            }else if(stag){
                if(bone=="Spine"){
                    if(y>=29)tone*=.69;
                    if(y<=18+(row%4==1?1:0))col=0xFFDEA3;
                    if(side && y>=22 && y<=27 && (row+y/3*3)%7<2 && y%4<=1)col=0xFFE5B6;
                }
                if(bone=="Neck" && z>14+(y-28)*.44)col=0xF3CB98;
                if(bone=="Head"){
                    if(side && z>=19 && z<=23 && y==38)col=0xEEC899;
                    if(side && z>=20 && z<=22 && y is 36 or 37)col=y==37 && z==21?0xFFEDCFu:0x25181Cu;
                    if(y<35)col=0xE6C396;
                }
                if(bone=="Leg" && y<9)tone*=.62;
                if(bone=="Antler")tone*=.85+(y-38)*.018;
            }else if(animal is Fox or Squirrel or Ferret or Rabbit){
                if(bone=="Spine"){
                    if(y>10)tone*=.83;
                    if(!basin){
                        // Fur follows the saddle and belly, including a fox's
                        // sunlit guard hairs. The raised bib stays modelled.
                        int shoulder=animal==Fox?17:animal==Rabbit?12:9;
                        if(side && y>=shoulder-1 && z<2)tone*=1.17;
                        if(side && y<shoulder-4+(row%5<2?1:0) && z<5)tone*=.81;
                        if(animal==Fox && y>=19 && Math.Abs(z+x*2-4)<3)tone*=1.14;
                    }
                    if(side && y<7+(row%5<2?1:0))col=Mix(col,0xFFE6C1,.76);
                    if(animal==Fox && z>6 && y<10+(row%3))col=Mix(col,0xFFE9CB,.85);
                }
                if(bone=="Head" && animal==Fox && side && y<17+row%2 && z<=13)col=Mix(col,0xFFF2D8,.88);
                if(bone.StartsWith("Tail") && animal==Fox){
                    if(z< -23+x%3)col=Mix(col,0xFFF2CD,.94);
                    else if(z< -19+x%2)tone*=.63;
                }
            }else if(animal is Chicken or Duck or MothMouse or SkyBeak){
                if(bone.StartsWith("Wing")){
                    if((y+row/3)%5==0)tone*=.68;
                    if((y+row/3)%5==1)tone*=1.15;
                }
            }else if(animal is Crab or GiantCrab or Golem){
                if((x+y+row/3)%7==0)tone*=.78;
            }else{
                bool cold=basin || animal is Drake or Raptor;
                uint stripe=basin?0x25214Fu:cold?0x103344u:0x392326u;
                uint glint=basin?0x87F4F3u:animal==Drake?0x76ECD2u:0xFBCB80u;
                if(bone is "Spine" or "Neck" || bone.StartsWith("Hind")){
                    int top=animal switch{
                        Tyrannosaur or SailBack=>42,Raptor=>35,Drake=>29,LongNeck=>39,_=>26
                    };
                    int spacing=animal is Tyrannosaur or SailBack or LongNeck?10:7;
                    int band=(row+y/3+((row/spacing)&1))%spacing;
                    int edge=top-13-(row/spacing*7%6);
                    bool giant=animal is Tyrannosaur or SailBack;
                    if(bone=="Spine" && (giant || animal is Compy or CrestRunner or CrestGrazer)){
                        // Sweep across the ribs in bind space. Leave sail tips,
                        // teeth, glowing ridges and separate feathers in relief.
                        int depth=giant?12:8;
                        int period=giant?8:5;
                        int line=(row*3+(top-y)*2+Math.Abs(z)/2)%(period*3);
                        int bottom=top-depth+(row/period*5%4);
                        if(y>=bottom && y<top+2 && line<3+(y-bottom)/2)
                            col=Mix(col,stripe,.75);
                        else if(side && y>=bottom-2 && y<=bottom+1 && line<5)
                            col=Mix(col,basin?glint:animal==SailBack?0xB2D3BAu:0xF5AF58u,.69);
                    }else{
                        if(y>=edge && band<2+(y-edge)/7)col=Mix(col,stripe,.62);
                        if(side && y>=edge-3 && y<edge+4 && band is 3 or 4 && (y+row/spacing)%5<2)col=Mix(col,glint,.77);
                    }
                    if(y>=top-3)tone*=.79;
                    if(y<=edge && fleck<3)tone*=1.16;
                }
                if(bone.StartsWith("Plume") && (row+x/2)%10<4)col=Mix(col,stripe,.49);
                if(bone=="Head" && side && fleck<4)tone*=1.17;
                if(bone=="Jaw" && (row+2)%4==0)tone*=.78;
                if(bone.StartsWith("Wing") && (row+y/2)%6==0)tone*=.71;
            }
            uint Channel(int shift)=>(uint)Math.Clamp(((col>>shift)&255)*tone,0,255);
            return 0xff000000|Channel(16)<<16|Channel(8)<<8|Channel(0);
        }
    }
}
