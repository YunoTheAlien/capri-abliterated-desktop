using BlockPlacer.Gameplay;
using System.Windows.Media.Media3D;

namespace BlockPlacer.Workshop;

// Stable visual proportions, independent of palette rolls and save format.
// Never put a per-animal variation in the shared mesh cache.
internal readonly record struct AdultShape(int HeightStep,int ChestStep)
{
    internal static AdultShape For(Animal actor){
        if(actor.Young || !TameLook.Supported(actor.Kind))return default;
        // Mix sequential birth IDs as well as deterministic wild spawn IDs.
        ulong roll=unchecked((ulong)actor.Id+0x9E3779B97F4A7C15UL);
        roll=unchecked((roll^(roll>>30))*0xBF58476D1CE4E5B9UL);
        roll=unchecked((roll^(roll>>27))*0x94D049BB133111EBUL);
        roll^=roll>>31;
        return new((int)(roll%5)-2,(int)((roll>>32)%5)-2);
    }

    public double Scale=>1+HeightStep*.02;
    // Both leaves follow one spine-local translation, not two independent swings.
    // One authored unit is 1/32 block. No oscillator state to drift on loop or seek.
    internal static Vector3D Motion(CreatureMove move,double phase){
        static double Pulse(double t){
            if(t<=0 || t>=1)return 0;
            return Math.Sin(t*Math.Tau)*Math.Sin(t*Math.PI)*(1-t)*2;
        }
        double beat=phase*Math.Tau;
        var (up,side)=move switch{
            CreatureMove.Walk=>(.39*Math.Sin(2*beat-.48),.10*Math.Sin(beat-.25)),
            CreatureMove.Fly=>(.28*Math.Sin(beat-.6),.045*Math.Sin(beat)),
            CreatureMove.Jump=>(.46*Pulse((phase-.16)/.32)+.64*Pulse((phase-.755)/.245),0d),
            CreatureMove.Attack=>(.37*Pulse((phase-.34)/.42),.11*Pulse((phase-.28)/.5)),
            _=>(0d,0d)
        };
        return new(Math.Clamp(side,-.11,.11)/32,Math.Clamp(up,-.5,.5)/32,0);
    }

    public Model3D Fit(string joint,Point3D anchor,Model3D mesh){
        if(ChestStep==0 || joint is not ("Chest L" or "Chest R"))return mesh;
        // The two attachment leaves keep their common seam and root. Body
        // clothing that covers them already omits both bones in ReadCubeRig.
        var fitted=new Model3DGroup{
            Transform=new ScaleTransform3D(1,1+ChestStep*.03,1+ChestStep*.085,anchor.X,anchor.Y,anchor.Z),
            Children={mesh}
        };
        fitted.Freeze();
        return fitted;
    }
}
