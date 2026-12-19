using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Species;

namespace BlockPlacer.Workshop;

// Degrees about the joint's bind pivot. The field guide exporter samples these
// same C# curves. Contact, world translation and damage remain host decisions.
internal enum CreatureMove { Idle, Walk, Fly, Jump, Sit, Attack, Die }
internal static class CreatureMotion
{
    public static double Span(Species kind,CreatureMove move)=>move switch{
        CreatureMove.Walk=>Math.Clamp(.59+Wildlife.Breeds[kind].Height*.14,.62,1.65),
        CreatureMove.Fly=>kind switch{MothMouse=>.35,Chicken=>.46,Drake or Cinderbell or Ribbonkite=>1.24,_=>.83},
        CreatureMove.Jump=>1.32,CreatureMove.Attack=>1.28,CreatureMove.Die=>2.05,
        CreatureMove.Sit=>3.2,_=>4.2
    };
    // The heavy shell shifts onto three feet before one reaches forward.
    // Counter-rotate the pad to keep the sole flat through the support arc.
    internal static (double Pitch,double Yaw,double Roll) TortoiseWalk(string bone,double phase){
        double wave=phase*Math.Tau;
        if(bone=="Head")return (1.7*Math.Sin(2*wave),3*Math.Cos(wave),0);
        if(bone=="Tail")return (0,5*Math.Sin(wave),0);
        int side=bone.EndsWith(" L",StringComparison.Ordinal)?-1:1;
        bool front=bone.StartsWith("Front",StringComparison.Ordinal)||bone.StartsWith("Wrist",StringComparison.Ordinal);
        bool rear=bone.StartsWith("Hind",StringComparison.Ordinal)||bone.StartsWith("Hock",StringComparison.Ordinal);
        if(!front && !rear)return default;
        double t=(phase+(side<0?.5:0)+(front?.25:0))%1;
        double arc=t<.25?t*4:1-(t-.25)/.75;
        double pitch=8*Math.Cos(Math.PI*arc);
        double roll=t<.25?side*14*Math.Pow(Math.Sin(Math.Tau*2*t),2):0;
        return bone.StartsWith("Wrist",StringComparison.Ordinal)||bone.StartsWith("Hock",StringComparison.Ordinal)
            ?(-pitch,0,-roll):(pitch,0,roll);
    }

    internal const double FoldAngle=148;
    // Resolve a turn about the shared middle finger (0, -.6, -.8)
    // into the same X, Y, Z order used by the desktop and the guide.
    static (double,double,double) Unfold(double side,double t){
        const double deg=180/Math.PI;
        double angle=side*t*FoldAngle/deg;
        double c=Math.Cos(angle),s=Math.Sin(angle);
        return (Math.Atan2(.48*(1-c),.64+.36*c)*deg,Math.Asin(-.6*s)*deg,Math.Atan2(-.8*s,c)*deg);
    }
    // The primaries tuck under the coverts on landing. At full reach the wrist
    // follows the shoulder by a fraction of a beat and the toes trail behind.
    public static (double Pitch,double Yaw,double Roll) BirdFlight(string name,int i,double phase,bool longNeck,double? opening=null){
        // The preview has a fixed three-beat flight. Live glides can last any length.
        double ease=opening??Math.Clamp(Math.Min(phase,3-phase)*2,0,1);
        double spread=ease*ease*(3-2*ease);
        double t=phase*Math.Tau,side=name.EndsWith(" L",StringComparison.Ordinal)?-1:1;
        var pose=Turn(Chicken,CreatureMove.Fly,name,i,phase);
        return name switch{
            "Neck" when longNeck=>((64+3*Math.Sin(t))*spread,0,0),
            "Head" when longNeck=>((-63-2*Math.Sin(t))*spread,0,0),
            "Hind L" or "Hind R" when longNeck=>((81+3*Math.Sin(t-.25))*spread,0,0),
            "Knee L" or "Knee R" when longNeck=>(-4*spread,0,0),
            "Wing L" or "Wing R"=>(0,0,side*spread*(81+32*Math.Sin(t))),
            "Primaries L" or "Primaries R"=>((-78+8*Math.Sin(t-.86))*spread,side*10*spread,0),
            _=>(pose.Pitch*spread,pose.Yaw*spread,pose.Roll*spread)
        };
    }
    public static (double Pitch,double Yaw,double Roll) DrakeFlight(string bone,int i,double phase,double spread){
        if(bone is "Web L" or "Web R"){
            double open=Math.Clamp((spread-.32)/.68,0,1);
            return Unfold(bone=="Web L"?-1:1,open*open*(3-2*open));
        }
        var pose=Turn(Drake,CreatureMove.Fly,bone,i,phase);
        // Open at the shoulder first. The membrane follows and folds away first on landing.
        double f=bone.StartsWith("Sail",StringComparison.Ordinal)?Math.Max(0,(spread-.12)/.88):spread;
        double blend=f*f*(3-2*f);
        return (pose.Pitch*blend,pose.Yaw*blend,pose.Roll*blend);
    }
    // Fold the primaries back past the elbow. The wrist lags the shoulder,
    // keeping the tips by the hips even while the shoulders lift with a step.
    public static (double Pitch,double Yaw,double Roll) HarpyWing(string bone,double ground,double flight,double spread,bool walking){
        double side=bone.EndsWith(" L",StringComparison.Ordinal)?-1:1;
        bool wrist=bone.StartsWith("Wrist",StringComparison.Ordinal);
        double a=Math.Tau*ground,beat=Math.Sin(a-.18*side),lag=Math.Sin(a-.7-.18*side);
        double flick=walking?0:Math.Pow(Math.Max(0,Math.Sin(a*2+side*.6)),8);
        double shoulder=-64+(walking?3:4)*beat+5*flick;
        double pitch=wrist?6-3*lag:6+2*beat;
        double yaw=wrist?146-3*lag-5*flick:shoulder;
        double roll=wrist?-2+4*lag:-10+(walking?6:4)*beat+7*flick;
        double flap=Math.Sin(Math.Tau*flight-(wrist?.96:0));
        double open=spread*spread*(3-2*spread);
        return (pitch*(1-open),side*(yaw*(1-open)+(wrist?7:3)*open),
            side*(roll*(1-open)+open*(wrist?18*flap:8+35*flap)));
    }
    public static bool HarpyFeather(string bone)=>bone is "Wing L" or "Wing R" or "Wrist L" or "Wrist R";

    public static (double Pitch,double Yaw,double Roll) Turn(Species k,CreatureMove move,string bone,int i,double u){
        if(LandView.IsDragon(k))k=Drake;
        if(bone.StartsWith("Trunk ",StringComparison.Ordinal) && int.TryParse(bone.AsSpan(6),out int segment)){
            double wave=u*Math.Tau-segment*.36;
            return move switch{
                CreatureMove.Die=>(-7*u,4*u,0),
                CreatureMove.Sit=>(-6,2*Math.Cos(wave),0),
                CreatureMove.Attack=>(-16*Math.Pow(Math.Sin(u*Math.PI),3),0,0),
                CreatureMove.Walk=>(3*Math.Sin(wave),5*Math.Cos(wave),0),
                _=>(-8*Math.Pow(Math.Max(0,Math.Sin(wave)),3),3*Math.Cos(wave),0)
            };
        }
        if(move==CreatureMove.Die)return CreatureFall.Turn(k,bone,i,u);
        if(k==Harpy && move!=CreatureMove.Sit && HarpyFeather(bone)){
            double open=move switch{
                CreatureMove.Fly=>1,CreatureMove.Jump=>Math.Pow(Math.Sin(Math.PI*u),2),
                CreatureMove.Attack=>.76*Math.Pow(Math.Sin(Math.PI*u),4),_=>0
            };
            return HarpyWing(bone,u,u,open,move==CreatureMove.Walk);
        }
        double cycle=u*Math.Tau,beat=Math.Sin(cycle);
        double s=bone.EndsWith(" L",StringComparison.Ordinal)?-1:1;
        bool rear=bone is "Hind L" or "Hind R",front=bone is "Front L" or "Front R";
        bool wing=bone is "Wing L" or "Wing R",arm=bone is "Arm L" or "Arm R" or "Claw L" or "Claw R";
        bool ankle=bone.StartsWith("Knee",StringComparison.Ordinal);
        bool head=bone=="Head",neck=bone=="Neck",torso=bone=="Spine";
        bool tail=bone.StartsWith("Plume",StringComparison.Ordinal)||bone.StartsWith("Tail",StringComparison.Ordinal);
        bool coil=bone.StartsWith("Coil",StringComparison.Ordinal);
        bool ear=bone is "Ear L" or "Ear R" or "Fin L" or "Fin R";
        bool upright=k is Wolfkin or Golem or Harpy or Lamia or Centaur or Siren or Arachne;
        double x=0,y=0,z=0;
        if(tail || coil)y=(coil?3:bone=="Tail"?9:4)*Math.Sin(cycle-.56*i);
        if(ear)x=-13*Math.Pow(Math.Max(0,Math.Sin(2*cycle+i*.16)),12);
        if(bone=="Jaw")x=2+2*beat;
        if(head){y=6*beat;x=4*Math.Sin(2*cycle);}
        if(wing)z=s*3*beat;
        static double Ease(double f){f=Math.Clamp(f,0,1);return f*f*(3-2*f);}
        // Alternate diagonal pairs. The foot swings back under its own knee.
        if(k==Arachne && (front || rear || bone.Contains("Inner",StringComparison.Ordinal) ||
                bone.Contains("Outer",StringComparison.Ordinal) || bone.StartsWith("Tarsus",StringComparison.Ordinal))){
            bool shin=bone.StartsWith("Tarsus",StringComparison.Ordinal);
            double leg=s*(bone.Contains("Front",StringComparison.Ordinal)||bone.Contains("Outer",StringComparison.Ordinal)?1:-1);
            double lift=Math.Max(0,leg*Math.Cos(cycle));
            if(move==CreatureMove.Walk)return (0,shin?0:leg*beat*10,s*lift*(shin?-7:14));
            if(move==CreatureMove.Sit)return (0,0,s*(shin?16: -19+beat*1.2));
        }
        if(k is Crab or GiantCrab){
            if(move==CreatureMove.Idle && arm)return (-8+8*Math.Sin(cycle+s),s*(4+5*beat),0);
            if(move==CreatureMove.Sit){
                if(arm)return (6,-s*(29+3*beat),0);
                if(front || rear || bone.StartsWith("Mid",StringComparison.Ordinal))return (0,0,13*s);
            }
        }
        if(coil && move==CreatureMove.Sit)return (0,i>=9?16+beat:0,0);
        switch(move){
            case CreatureMove.Idle:
                if(head){y+=17*Math.Pow(Math.Max(0,Math.Sin(cycle)),4);z=6*Math.Sin(2*cycle);}
                if(neck)x=9*Math.Pow(Math.Max(0,-beat),4);
                if(bone=="Jaw")x+=12*Math.Pow(Math.Max(0,-beat),8);
                break;
            case CreatureMove.Walk:
                double stride=k is LongNeck or PlateBack or ThreeHorn or ClubTail?16:24;
                if(front || arm || rear)x=(rear?1:-1)*s*beat*stride*(arm?.68:1);
                if(ankle)x=18*Math.Max(0,-s*Math.Cos(cycle));
                if(bone is "Hock L" or "Hock R")x=-9*s*beat;
                if(bone is "Elbow L" or "Elbow R")x=-15*Math.Max(0,s*Math.Cos(cycle));
                if(bone is "Outer L" or "Outer R" or "Mid R" or "Mid L" or "Inner L" or "Inner R")x=(bone.StartsWith("Inner",StringComparison.Ordinal)?1:-1)*s*beat*17;
                if(neck)x=3*Math.Cos(cycle*2);
                if(head)y=3*beat;
                if(coil)y*=2.5;
                break;
            case CreatureMove.Fly:
                // Unfold the wrist before the downstroke. The ribs fan out
                // along local X, with the membrane trailing the shoulder.
                if(wing)z=s*(k==Drake?-51+19*beat:k is Harpy or SkyBeak?14+33*beat:68+35*beat);
                if(bone is "Sail L" or "Sail R"){
                    x=90;
                    z=s*(-31+10*Math.Sin(cycle-.94));
                }
                if(bone is "Web L" or "Web R")return Unfold(s,1);
                if(bone is "Wrist L" or "Wrist R")z=s*19*Math.Sin(cycle-.95);
                if(front || rear)x=44+8*beat;
                if(head)x=-8+4*beat;
                if(neck)x=7;
                if(tail)x=1.4*Math.Sin(cycle-i*.42);
                break;
            case CreatureMove.Sit:
                if(rear)x=-65;
                if(front)x=16;
                if(ankle)x=88;
                if(torso && !upright)x=-12;
                if(neck)x=9;
                if(ear)x+=11;
                if(tail)y+=bone=="Tail"?26:10;
                if(head)z=7*beat;
                break;
            case CreatureMove.Jump:
                double air=Ease((u-.15)/.2)*Ease((.85-u)/.23);
                double dip=Math.Pow(Math.Sin(Math.PI*Math.Clamp(u/.27,0,1)),2)+Math.Pow(Math.Sin(Math.PI*Math.Clamp((u-.7)/.3,0,1)),2);
                if(rear)x=-31*air-24*dip;
                if(front || arm)x=39*air+15*dip;
                if(ankle)x=46*air+35*dip;
                if(head || neck)x=-12*air+8*dip;
                if(wing)z=s*(k==Drake?-19:43)*air;
                if(torso)x=-13*Math.Sin(2*cycle)*air;
                break;
            case CreatureMove.Attack:
                double wind=Ease(u/.29)*Ease((.43-u)/.14);
                double lunge=Ease((u-.25)/.16)*Ease((.85-u)/.34);
                if(neck || head)x=-15*wind+(upright?6:13)*lunge;
                if(bone=="Jaw")x=31*Ease(u/.27)*Ease((.51-u)/.13);
                if(torso)x=-6*wind+9*lunge;
                if(arm){x=-38*wind+66*lunge;y=-s*23*lunge;}
                if(front)x=12*wind-18*lunge;
                if(wing)z=s*(k==Drake?-14:38)*wind;
                if(tail)y+=8*wind-7*lunge;
                break;
        }
        return (x,y,z);
    }
}
