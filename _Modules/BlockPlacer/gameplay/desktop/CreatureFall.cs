using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Species;

namespace BlockPlacer.Workshop;

// A limited hinge falling under gravity against a damped stop. Integrate once
// at a fixed rate so seeking, dropping a frame and watching live all agree.
internal static class CreatureFall
{
    static readonly double[] motion=Simulate();
    static double[] Simulate(){
        var path=new double[121];
        double angle=0,speed=0;
        for(int i=1;i<path.Length;i++){
            double torque=angle<1?6+11*Math.Sin(angle*1.57):0;
            speed=Math.Clamp(speed+(torque-1.8*speed)/120,-1,3.4);
            angle+=speed/120;
            if(angle>=1){angle=1;speed=-.14*speed;}
            path[i]=Math.Clamp(angle,0,1);
        }
        Array.Fill(path,1.0,108,path.Length-108);
        return path;
    }
    static double Drop(double phase){
        double f=Math.Clamp(phase,0,1)*120;
        int i=Math.Min(119,(int)f);
        return motion[i]+(motion[i+1]-motion[i])*(f-i);
    }
    internal static (double Pitch,double Yaw,double Roll) Turn(Species k,string bone,int i,double u){
        double s=bone.EndsWith(" L",StringComparison.Ordinal)?-1:1;
        double hip=Drop((u-.04)*1.45),limb=Drop((u-.02-.024*(i%4))*1.85);
        double lag=Drop((u-.14-.012*(i%3))*1.48);
        bool front=bone is "Front L" or "Front R",rear=bone is "Hind L" or "Hind R";
        // Forelegs fail first. The hocks trail the hip and the neck arrives
        // last. A short-legged animal can settle on its belly without rolling.
        // A new animal defaults to buckling at the legs. Only specialised
        // bodies need to opt out. A lateral spin is never the fallback.
        bool biped=k is Raptor or Tyrannosaur or SailBack or Compy or CrestRunner or Pachy or CrestGrazer;
        bool crouch=!biped && k is not (Crab or GiantCrab or Harpy or Golem or Siren or Lamia or Arachne or Wolfkin);
        bool bird=k is Chicken or Duck or SkyBeak || Wildlife.HasPrimaries(k);
        if(crouch){
            double kneel=Drop((u-.01)*2.1),haunch=Drop((u-.11)*1.75);
            if(k==Centaur){
                if(bone=="Spine")return (14*kneel-8*haunch,-4*lag,3*hip);
                if(bone=="Head")return (26*lag,-15*lag,8*lag);
                if(bone.StartsWith("Arm",StringComparison.Ordinal))return (-37*limb,0,s*13*limb);
                if(bone.StartsWith("Elbow",StringComparison.Ordinal))return (-26*lag,0,0);
                if(bone.StartsWith("Fold ",StringComparison.Ordinal))return ((bone.Contains("Front")?-1:1)*44*lag,0,0);
            }
            if(k==LongNeck){
                if(bone=="Neck")return (44*lag,19*hip,0);
                if(bone=="Head")return (-36*lag,-8*lag,5*lag);
                if(bone.StartsWith("Neck ",StringComparison.Ordinal))
                    return (2*Drop((u-.14-.015*i)*1.64),-3*lag,0);
            }
            if(bone=="Spine")return (10*(kneel-haunch)+(bird?10:1)*lag,0,(bird?-8:3)*hip);
            if(front || rear || bone.StartsWith("Mid",StringComparison.Ordinal)){
                double bend=rear?-82:bird?86:80;
                return ((bend+3*s)*(front?kneel:haunch),0,s*8*limb);
            }
            if(bone.StartsWith("Knee",StringComparison.Ordinal) || bone.StartsWith("Elbow",StringComparison.Ordinal))
                return (26*lag,0,0);
            if(bone.StartsWith("Hock",StringComparison.Ordinal))return (-19*lag,0,0);
            if(k==SkyBeak && bone=="Head")return (39*lag,12*lag,76*lag);
            if(k==Squirrel && bone=="Tail tip")return (-46*lag,0,0);
            if(k==MothMouse && bone.StartsWith("Ear",StringComparison.Ordinal))return (-48*lag,0,-s*23*lag);
            if(bone=="Head")return ((bird?29:11)*lag,27*lag,-18*lag);
            if(bone=="Neck")return ((k is ClubTail or PlateBack or ThreeHorn?-6:15)*lag,8*lag,0);
            if(bone is "Wing L" or "Wing R")return (0,s*18*lag,s*(k==SkyBeak?-12:bird?22:5)*limb);
            if(bone.StartsWith("Tail",StringComparison.Ordinal) || bone.StartsWith("Plume",StringComparison.Ordinal))
                return (bone=="Tail" && k==Squirrel?-49*lag:0,5*lag,0);
        }
        if(biped){
            // Thighs fold forward and shins tuck back. The chest settles
            // between the arms before the head comes to rest.
            double sink=Drop((u-.015)*2.1),settle=Drop((u-.18)*1.5);
            if(bone=="Spine")return (14*settle-4*sink,0,-5*hip);
            if(rear)return ((-62+4*s)*sink,0,s*14*limb);
            if(bone.StartsWith("Knee",StringComparison.Ordinal))return (116*sink,0,0);
            if(bone.StartsWith("Hock",StringComparison.Ordinal))return (-58*settle,0,0);
            if(front || bone.StartsWith("Arm ",StringComparison.Ordinal))return ((38+s*9)*limb,0,s*22*hip);
            if(bone=="Neck")return (21*lag,-14*settle,0);
            if(bone=="Head")return (6*Drop((u-.29)*1.54),-16*lag,-9*lag);
            if(bone.StartsWith("Plume",StringComparison.Ordinal) || bone.StartsWith("Tail",StringComparison.Ordinal))
                return (0,4*lag,0);
        }
        if(k is Crab or GiantCrab){
            if(bone.StartsWith("Claw",StringComparison.Ordinal))return (-10*lag,-12*s*lag,0);
            return bone=="Shell"?default:(0,s*10*limb,s*36*limb);
        }
        // The waist gives way while the spider abdomen or serpent coils stay planted.
        if(k==Lamia && bone=="Coil 0")return (-142*hip,0,0);
        if(k==Siren && front)return ((-26+s*9)*limb,0,s*19*limb);
        if(k==Siren && bone.StartsWith("Plume ",StringComparison.Ordinal))
            return (bone=="Plume 0"?-83*hip:0,s*6*lag,0);
        if(k==Siren && bone=="Head")return (12*lag,-21*lag,-27*lag);
        if(k==Arachne){
            if(bone=="Carapace")return (-94*hip,0,0);
            if(bone.StartsWith("Tarsus",StringComparison.Ordinal))return (0,0,s*16*limb);
            if(front || rear || bone.StartsWith("Inner",StringComparison.Ordinal) ||
                bone.StartsWith("Outer",StringComparison.Ordinal))return (-94*hip,-s*(rear?56:front?8:bone.StartsWith("Inner",StringComparison.Ordinal)?18:36)*hip,0);
        }
        if(bone=="Spine")return k switch{
            Arachne=>(94*hip,0,0),Lamia=>(142*hip,0,0),
            Harpy=>(87*hip,9*lag,4*hip),
            Golem=>(-86*hip,0,0),
            Wolfkin=>(84*hip,7*lag,-6*hip),
            Siren=>(84*hip,-9*lag,4*hip),
            _=>default
        };
        if(k==Harpy && bone=="Tail")return (26*lag,0,0);
        if(k==Harpy){
            if(rear)return (-9*s*limb,0,s*9*limb);
            if(bone.StartsWith("Shin",StringComparison.Ordinal))return (15*lag,0,0);
            if(bone=="Head")return (-8*lag,48*lag,0);
        }
        if(k==Golem && (front || rear))return ((front?-27:18)*limb,0,s*12*limb);
        if(bone=="Head")return (15*lag,(k is Arachne or Lamia?54:0)*lag,0);
        if(bone is "Antler L" or "Antler R" or "Ear L" or "Fin L")return (0,0,-26*lag);
        if(bone=="Neck")return (9*lag,0,0);
        if(bone=="Jaw")return (9*lag,0,0);
        if(bone.StartsWith("Arm",StringComparison.Ordinal))return ((-34+23*s)*limb,0,s<0?9*limb:0);
        if(bone.StartsWith("Elbow",StringComparison.Ordinal))return (-42*lag,0,0);
        if(front || rear || bone.StartsWith("Mid",StringComparison.Ordinal)){
            double angle=rear?-36:37;
            if(k is Harpy or Wolfkin or Golem or Siren)angle=-16;
            return ((angle+s*17)*limb,0,s<0?(k==Golem?20:6)*limb:0);
        }
        if(bone.StartsWith("Shin",StringComparison.Ordinal) || bone.StartsWith("Knee",StringComparison.Ordinal))
            return ((42+14*s)*lag,0,0);
        if(bone.StartsWith("Hock",StringComparison.Ordinal))return (-23*lag,0,0);
        if(bone.StartsWith("Tail",StringComparison.Ordinal) || bone.StartsWith("Plume",StringComparison.Ordinal))
            return ((bone=="Tail"?16:3)*Drop((u-.07-.012*(i%12))*1.55),0,0);
        if(k==Harpy && CreatureMotion.HarpyFeather(bone)){
            var idle=CreatureMotion.HarpyWing(bone,0,0,0,false);
            bool wrist=bone.StartsWith("Wrist",StringComparison.Ordinal);
            double t=wrist?lag:hip;
            return (idle.Pitch*(1-t)-(wrist?7:16)*t,idle.Yaw*(1-t)+(wrist?5:-3)*s*t,idle.Roll*(1-t)-(wrist?4:18)*s*t);
        }
        if(bone is "Wing L" or "Wing R")return (0,s*32*hip,0);
        return default;
    }
}
