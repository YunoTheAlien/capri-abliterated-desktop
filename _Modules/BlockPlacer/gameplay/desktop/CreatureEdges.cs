using System.Windows.Media.Media3D;
using static System.Windows.Media.Media3D.Vector3D;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // A final seam check for overlapping solid edges, not a way to draw markings.
    // Work in author units (32 per block) once while building the shared mesh.
    // Never push a joint, alter collision, or bias a whole material at draw time.
    internal sealed class CreatureEdges
    {
        readonly record struct Panel(Vector3D Centre,Vector3D U,Vector3D V,double Width,double Height)
        {
            public bool Covers(in Panel b){
                var delta=b.Centre-Centre;
                bool Apart(Vector3D axis,double radius,Panel other)=>
                    Math.Abs(DotProduct(delta,axis))>=radius+
                    Math.Abs(DotProduct(other.U,axis))*other.Width+Math.Abs(DotProduct(other.V,axis))*other.Height;
                return !Apart(U,Width,b) && !Apart(V,Height,b) && !Apart(b.U,b.Width,this) && !Apart(b.V,b.Height,this);
            }
        }

        readonly Dictionary<(int,int,int),List<Panel>> planes=[];
        readonly Stack<List<Panel>> spare=[];
        public void BeginBone(){
            foreach(var layer in planes.Values){
                layer.Clear();
                spare.Push(layer);
            }
            planes.Clear();
        }

        // Only separate same-facing rectangles that occupy the same plane AND
        // overlap in area. A bevel, adjacent tile or opposite face stays intact.
        double Lip(Vector3D normal,Panel face){
            static int Key(double x)=>(int)Math.Round(x*100000);
            var key=(Key(normal.X),Key(normal.Y),Key(normal.Z));
            if(!planes.TryGetValue(key,out var layer))planes.Add(key,layer=spare.Count>0?spare.Pop():[]);
            const double step=.024;
            double sign=normal.Y<-.99999?-1:1,offset=0;
            for(int index=0;index<layer.Count;index++){
                var prior=layer[index];
                double gap=DotProduct(prior.Centre-face.Centre,normal)*sign;
                if(Math.Abs(gap-offset)<.002 && face.Covers(prior)){
                    offset=gap+step;
                    index=-1; // The new plane may already be occupied.
                }
            }
            offset*=sign;
            layer.Add(face with{Centre=face.Centre+normal*offset});
            return offset;
        }

        public void Seat(Matrix3D rotation,ref double x,ref double y,ref double z,ref double w,ref double h,ref double d){
            var centre=new Vector3D(x,y+h/2,z);
            var i=rotation.Transform(new Vector3D(1,0,0));
            var j=rotation.Transform(new Vector3D(0,1,0));
            var k=rotation.Transform(new Vector3D(0,0,1));
            double left=Lip(-i,new(centre-i*(w/2),j,k,h/2,d/2));
            double right=Lip(i,new(centre+i*(w/2),j,k,h/2,d/2));
            double bottom=Lip(-j,new(centre-j*(h/2),i,k,w/2,d/2));
            double top=Lip(j,new(centre+j*(h/2),i,k,w/2,d/2));
            double back=Lip(-k,new(centre-k*(d/2),i,j,w/2,h/2));
            double front=Lip(k,new(centre+k*(d/2),i,j,w/2,h/2));
            x+=(right-left)/2;y-=bottom;z+=(front-back)/2;
            w+=left+right;h+=bottom+top;d+=back+front;
        }
    }
}
