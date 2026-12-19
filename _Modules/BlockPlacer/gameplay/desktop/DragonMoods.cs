using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

// The world already decides what the drake noticed. This layer gives that
// decision a gesture and runs on the existing near-model clock only.
internal enum DragonAct { Listen, Sniff, Bow, Startle, Sneeze }
internal static class DragonMoods
{
    public static double Seconds(DragonAct cue)=>cue switch{
        DragonAct.Listen=>2.8,DragonAct.Bow=>2.1,DragonAct.Sniff=>1.9,DragonAct.Startle=>1.3,_=>2.45
    };

    public static DragonAct? Cue(Reaction seen,Temperament nature)=>seen switch{
        Reaction.Interested=>DragonAct.Sniff,
        Reaction.Alert or Reaction.Flee or Reaction.Retreat=>DragonAct.Startle,
        Reaction.Sidestep=>DragonAct.Bow,
        Reaction.Approach or Reaction.Recall or Reaction.Watch=>nature switch{
            Temperament.Playful=>DragonAct.Bow,Temperament.Timid=>DragonAct.Startle,
            Temperament.Curious=>DragonAct.Sniff,_=>DragonAct.Listen
        },
        _=>null
    };

    internal static DragonAct Rest(Temperament nature)=>nature switch{
        Temperament.Playful=>DragonAct.Sneeze,Temperament.Curious=>DragonAct.Sniff,
        _=>DragonAct.Listen
    };

    internal static (double Pitch,double Yaw,double Roll) Gesture(DragonAct cue,string name,double u,LandView.DragonShape form){
        // Compact shapes move in short bursts. The long-necked kite follows
        // a sound with one ear first, then lets the pennants catch up.
        bool bell=form==LandView.DragonShape.Bell,kite=form==LandView.DragonShape.Kite;
        double s=name.EndsWith(" L",StringComparison.Ordinal)?-1:1;
        bool ear=name is "Fin L" or "Fin R",wing=name is "Wing L" or "Wing R";
        bool tail=name.StartsWith("Plume ",StringComparison.Ordinal);
        if(!ear && !wing && !tail && name is not ("Neck" or "Head" or "Jaw"))return default;
        double Pulse(double time,double width){
            double d=(u-time)/width;
            return Math.Abs(d)>=1?0:.5+.5*Math.Cos(Math.PI*d);
        }
        double hold=Pulse(.5,.5);
        if(tail && int.TryParse(name.AsSpan(6),out int joint)){
            double wave=Math.Sin((cue==DragonAct.Bow?6:3)*Math.PI*u-joint*.45);
            return (0,(cue==DragonAct.Bow?10:4)*hold*wave,0);
        }
        switch(cue){
            case DragonAct.Listen:
                double scan=Pulse(.3,.28)-.82*Pulse(.72,.25);
                if(ear)return (-24*Pulse(.26+s*.105,.15),s*hold*19,-s*hold*18);
                if(name=="Head")return (-5*hold,27*scan,(kite?31:20)*scan);
                if(name=="Neck")return (-10*hold,9*scan,0);
                break;
            case DragonAct.Sniff:
                double sniff=Pulse(.33,.105)+Pulse(.56,.11)+.55*Pulse(.78,.08);
                if(name=="Neck")return (hold*(bell?19:15),-6*hold,0);
                if(name=="Head")return (hold*7-10*sniff,9*hold,5*sniff);
                if(name=="Jaw")return (7*sniff,0,0);
                if(ear)return (12*sniff,0,-s*hold*12);
                break;
            case DragonAct.Bow:
                double dip=Pulse(.32,.29)+.76*Pulse(.69,.23);
                if(name=="Neck")return ((bell?26:22)*dip,0,0);
                if(name=="Head")return (-14*dip,8*hold,(kite?23:14)*Math.Sin(Math.Tau*u)*hold);
                if(name=="Jaw")return (17*dip,0,0);
                if(wing)return (0,0,-s*12*dip);
                if(ear)return (-23*dip,s*18*dip,0);
                break;
            case DragonAct.Startle:
                double jump=Pulse(.22,.22)+.32*Pulse(.58,.32);
                if(name=="Neck")return (-18*jump,0,0);
                // The kite looks back a second time, one ear trailing the turn.
                if(kite){
                    double glance=Pulse(.37,.235)-.94*Pulse(.71,.265);
                    if(name=="Head")return (15*jump,37*glance,16*glance);
                    if(ear)return (32*jump,s*22*Pulse(.65+.10*s,.20),s*26*jump);
                }
                if(name=="Head")return (15*jump,21*Pulse(.57,.32),0);
                if(name=="Jaw")return (15*jump,0,0);
                if(ear)return (34*jump,0,s*30*jump);
                if(wing)return (0,0,-s*19*jump);
                break;
            case DragonAct.Sneeze:
                double wind=Pulse(.32,.31),snap=Pulse(.595,.102),shake=Pulse(.79,.19)*Math.Sin(10*Math.PI*u);
                // A false start and puffed throat give the bell a hiccup before the sneeze.
                if(bell){
                    double hiccup=Pulse(.16,.115);
                    if(name=="Jaw")return (23*hiccup+9*wind+36*snap,0,0);
                    if(name=="Neck")return (21*snap-14*wind-10*hiccup,0,0);
                    if(wing)return (0,0,-s*(8*hiccup+14*snap));
                }
                if(name=="Neck")return (21*snap-14*wind,0,0);
                if(name=="Head")return (17*snap-9*wind,15*shake,9*shake);
                if(name=="Jaw")return (9*wind+28*snap,0,0);
                if(ear)return (40*snap,0,s*22*shake);
                if(wing)return (0,0,-s*14*snap);
                break;
        }
        return default;
    }
}

sealed partial class LandView
{
    sealed partial class Puppet
    {
        DragonAct? gesture;
        Reaction noticed;
        double began,nextIdle;
        void Express(Animal a,double time,bool sitting){
            if(!IsDragon(Kind) || Ghost || sitting || spread>0 || a.Gliding || a.Falling || a.Swimming){
                gesture=null;noticed=Reaction.None;
                return;
            }
            if(gesture is {} old && time-began>=DragonMoods.Seconds(old))gesture=null;
            if(noticed!=a.Response){
                noticed=a.Response;
                if(DragonMoods.Cue(noticed,a.Temper) is {} cue){
                    gesture=cue;began=time;
                }
                nextIdle=time+10+Math.Abs(a.Id%13);
            }
            if(gesture!=null || a.Walking || a.Response!=Reaction.None || time<nextIdle)return;
            if(nextIdle!=0){
                gesture=DragonMoods.Rest(a.Temper);
                began=time;
            }
            nextIdle=time+16+Math.Abs(a.Id%17);
        }
    }
}
