using BlockPlacer.Gameplay;
using System.Windows.Media.Media3D;
using V=System.Numerics.Vector3;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    static Matrix3D JointMatrix(Joint j,(double Pitch,double Yaw,double Roll) turn){
        var m=Matrix3D.Identity;
        if(turn.Pitch!=0)m.RotateAt(new(new(1,0,0),turn.Pitch),j.Pivot);
        if(turn.Yaw!=0)m.RotateAt(new(new(0,1,0),turn.Yaw),j.Pivot);
        if(turn.Roll!=0)m.RotateAt(new(new(0,0,1),turn.Roll),j.Pivot);
        return m;
    }

    sealed partial class Puppet
    {
        // Optional visual contact only. Never use wings as movement, placement or aim bounds.
        double span;
        bool WingObstructed(Valley land,Animal a){
            if(span==0)span=rig.Max(j=>j.Mesh.Bounds.X+j.Mesh.Bounds.SizeX);
            double right=Math.Cos(a.Heading),back=-Math.Sin(a.Heading),scale=a.Young?Wildlife.YoungScale:1;
            int y=(int)Math.Floor(a.Feet.Y+a.Form.Height*.65*scale);
            for(double d=span*scale;d>a.Form.Radius*scale;d-=.5){
                if(Blocked(d) || Blocked(-d))return true;
            }
            return false;
            bool Blocked(double d)=>Valley.Solid(land.Block((int)Math.Floor(a.Feet.X+right*d),y,(int)Math.Floor(a.Feet.Z+back*d)));
        }

        // Only a dying animal needs point samples. Retain its last live pose
        // during the first few frames so a flying or walking animal eases in.
        public double LastHeading=>heading;
        Matrix3D[]? start,chain;
        double lastRestY=double.NaN;
        FallPose? landing;
        public void Collapse(V at,double angle,bool young,double phase){
            if(phase>=1 && at.Y==lastRestY)return;
            if(phase>=1)lastRestY=at.Y;
            if(landing==null){
                start=pose.Select(p=>p.Matrix).ToArray();
                chain=new Matrix3D[rig.Length];
                landing=Landing(rig,Kind);
            }
            double floor=double.PositiveInfinity;
            for(int i=0;i<rig.Length;i++){
                var j=rig[i];
                var m=JointMatrix(j,landing.Turn(i,phase));
                if(phase<.08)m=BlendAt(j.Pivot,start![i],m,phase/.08);
                if(pose[i].Matrix!=m)pose[i].Matrix=m;
                if(j.Parent>=0)m*=chain![j.Parent];
                chain![i]=m;
                if(landing.Loose[i])continue;
                foreach(var p in landing.Points[i])floor=Math.Min(floor,p.X*m.M12+p.Y*m.M22+p.Z*m.M32+m.OffsetY);
            }
            var tr=Matrix3D.Identity;
            // Never turn a bent leg into upward motion at impact.
            tr.Translate(new(0,-Math.Max(0,floor),0));
            double size=young?Wildlife.YoungScale:shape.Scale;
            if(size!=1)tr.Scale(new(size,size,size));
            tr.Rotate(new(new(0,1,0),angle*180/Math.PI));
            tr.Translate(new(at.X,at.Y,at.Z));
            if(world.Matrix!=tr)world.Matrix=tr;
        }

        static Matrix3D BlendAt(Point3D pivot,Matrix3D from,Matrix3D to,double amount){
            static System.Numerics.Quaternion Rotation(Matrix3D m)=>System.Numerics.Quaternion.CreateFromRotationMatrix(
                new((float)m.M11,(float)m.M12,(float)m.M13,0,(float)m.M21,(float)m.M22,(float)m.M23,0,
                    (float)m.M31,(float)m.M32,(float)m.M33,0,0,0,0,1));
            var q=System.Numerics.Quaternion.Slerp(Rotation(from),Rotation(to),(float)amount);
            var result=Matrix3D.Identity;
            result.RotateAt(new(q.X,q.Y,q.Z,q.W),pivot);
            return result;
        }
    }

    // These are transient visual remains. The simulation already removed the
    // animal and settled its drops. Neither saved worlds nor targeting see them.
    sealed record Fall(Puppet Model,V Feet,double Heading,bool Young,double Time,double Floor);
    readonly List<Fall> falls=[];
    internal int FallingModels=>falls.Count;
    void ClearFall(int i){
        fauna.Children.Remove(falls[i].Model.Root);
        falls.RemoveAt(i);
    }
    internal void ShowFall(Animal a,double now){
        if(a.Health>0 || !visibleAnimals.Remove(a.Id,out var model))return;
        if(falls.Count>=8)ClearFall(0);
        double heading=model.LastHeading;
        if(model.Merged){
            fauna.Children.Remove(model.Root);
            model=new(a.Kind,crystal:a.Mutated,palette:a.Coat,look:model.Look,individual:a);
            fauna.Children.Add(model.Root);
        }
        var c=Cell.At(a.Feet);
        double floor=a.Feet.Y-36;
        for(int y=c.Y;y>=c.Y-36;y--){
            var tile=land.Block(c.X,y,c.Z);
            if(Valley.Solid(tile) || tile==Tile.Water){floor=Math.Min(a.Feet.Y,y+1);break;}
        }
        falls.Add(new(model,a.Feet,heading,a.Young,now,floor));
    }
    void AdvanceFalls(V eye,double now){
        for(int i=falls.Count-1;i>=0;i--){
            var f=falls[i];
            double t=Math.Max(0,now-f.Time);
            if(t>=2.8 || V.DistanceSquared(eye,f.Feet)>32*32){ClearFall(i);continue;}
            // Continuous acceleration up to 16 blocks/s. No impulse, horizontal
            // drift or bounce. Never step past the first occupied cell.
            double descent=t<1?8*t*t:16*t-8;
            double distance=f.Feet.Y-f.Floor;
            double impact=distance<=8?Math.Sqrt(distance/8):.5+distance/16;
            double phase=Math.Clamp((t-.65*impact)/CreatureMotion.Span(f.Model.Kind,CreatureMove.Die),0,1);
            var at=f.Feet with{Y=(float)Math.Max(f.Floor,f.Feet.Y-descent)};
            f.Model.Collapse(at,f.Heading,f.Young,phase);
        }
    }
}
