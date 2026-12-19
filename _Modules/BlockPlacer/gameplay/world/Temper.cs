using System.Numerics;
using System.Text.Json.Serialization;

namespace BlockPlacer.Gameplay;

public enum Temperament { Watchful, Timid, Curious, Playful }
public enum Reaction { None, Watch, Retreat, Approach, Sidestep, Recall, Interested, Flee, Alert }

public sealed partial class Animal
{
    // A seeded individual keeps its disposition through streaming, naming, capture
    // and release. Short-lived awareness is deliberately absent from save files.
    [JsonIgnore] public Temperament Temper {
        get{
            ulong key=unchecked((ulong)Id);
            key=unchecked((key^(key>>33))*0xff51afd7ed558ccdUL);
            return (Temperament)((key^(key>>33))&3);
        }
    }
    [JsonIgnore] public Reaction Response {get;internal set;}
    internal float? LastBearing;
    internal void Forget(){Response=Reaction.None;LastBearing=null;}
}

public sealed partial class Wildlife
{
    // One local reaction to the original impact. No chain alerts, per-frame
    // neighbourhood scans or knowledge of the player through a wall.
    void Startle(Valley land,ExplorerState p,Animal struck){
        const float range=7;
        foreach(var a in active){
            if(a.Kind!=struck.Kind || a.Owner>=0 || a.Mode!=Behaviour.Wild || !a.Out ||
                a.Burrow>0 || a.Route!=null || a.Descending || a.Surfacing || a.Retreat)continue;
            bool hit=a==struck;
            var delta=hit?p.Feet-a.Feet:struck.Centre-a.Centre;
            if(!hit){
                float d2=delta.LengthSquared();
                if(d2>range*range)continue;
                float d=MathF.Sqrt(d2);
                if(d>.01f && ClearRange(land,a.Centre,delta/d,d)<d)continue;
            }
            float bearing=delta.X*delta.X+delta.Z*delta.Z>.001f?
                MathF.Atan2(delta.X,delta.Z):a.Heading;
            // Pack hunters face the disturbance. Prey scatter away from it.
            bool watch=!hit && !a.Young && a.Kind is Species.Raptor or Species.Compy or Species.Wolfkin;
            a.LastBearing=null;
            a.Response=watch?Reaction.Alert:Reaction.Flee;
            a.Heading=watch?bearing:bearing+MathF.PI;
            a.Moving=watch?0:Math.Min(2,3/a.Form.Speed);
            a.Decision=a.Moving+1.1f;
        }
    }

    // Food is a visual cue, never an automatic purchase, feeding or capture.
    // Reuse the scheduled sight check and the same rations as animal care.
    static bool OffersMeal(ExplorerState p,Animal a){
        var held=p.Held();
        return AnimalFood.MatchesMeal(a.Kind,a.Mutated,held) &&
            (p.Creative || p.Bag.GetValueOrDefault(held)>0);
    }

    // Run only on a scheduled wander decision. The same solid cells that block
    // a crystal throw interrupt sight. A lost target gets one glance, no pursuit.
    static void Notice(Valley land,ExplorerState p,Animal a,float distanceSquared){
        float range=Math.Clamp(5+a.Form.Height,5,9);
        if(distanceSquared<=range*range){
            var delta=p.Eye()-a.Centre;
            float length=delta.Length();
            if(length>.01f && ClearRange(land,a.Centre,delta/length,length)>=length){
                float bearing=MathF.Atan2(delta.X,delta.Z);
                a.LastBearing=bearing;
                a.Heading=bearing;
                a.Response=Reaction.Watch;
                a.Moving=0;
                float distance=MathF.Sqrt(delta.X*delta.X+delta.Z*delta.Z);
                float gap=1.65f+a.Form.Radius;
                if(OffersMeal(p,a)){
                    a.Response=Reaction.Interested;
                    // A timid animal hangs back. A curious one comes close
                    // enough to inspect the food, without entering the player.
                    float stop=gap+(a.Temper switch{
                        Temperament.Timid=>1.15f,Temperament.Watchful=>.65f,
                        Temperament.Playful=>.32f,_=>0f});
                    a.Decision=.7f+(a.Id&3)*.1f;
                    a.Moving=Math.Clamp((distance-stop)/a.Form.Speed,0,a.Decision);
                    return;
                }
                switch(a.Temper){
                    case Temperament.Timid when distance<range*.8f:
                        a.Response=Reaction.Retreat;
                        a.Heading+=MathF.PI;
                        a.Moving=Math.Min(1.4f,2.5f/a.Form.Speed);
                        break;
                    case Temperament.Curious when distance>gap+.4f:
                        a.Response=Reaction.Approach;
                        a.Moving=Math.Min(.86f,(distance-gap)/a.Form.Speed);
                        break;
                    case Temperament.Playful when distance>gap*.7f:
                        a.Response=Reaction.Sidestep;
                        a.Heading+=((a.Id&1)==0?1:-1)*MathF.PI*.5f;
                        a.Moving=Math.Min(.68f,1.1f/a.Form.Speed);
                        break;
                }
                return;
            }
        }
        if(a.LastBearing is float last){
            a.Heading=last;a.Moving=0;a.Decision=1.2f;
            a.Response=Reaction.Recall;a.LastBearing=null;
        }else a.Forget();
    }
}
