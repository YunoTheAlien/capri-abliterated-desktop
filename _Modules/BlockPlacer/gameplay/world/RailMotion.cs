namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // All distances are in blocks along the complete itinerary. A long
    // vehicle can straddle two legs. The conflict limits already include
    // the overhang and the last axle, so do not pad those twice.
    internal sealed class Journey
    {
        internal readonly Leg[] Legs;
        readonly Route train;
        readonly float[] offsets;
        internal readonly float Length;
        readonly float cruise,brake;
        internal float Distance,Speed;
        internal bool Waiting;
        internal float Range=>Length-(train.Heavy?train.HalfLength*2:0);
        internal float Centre=>Distance+(train.Heavy?train.HalfLength:0);
        internal Cell Target=>Legs[^1].Line.To;
        internal readonly record struct Pass(Section Signal,float Start,float End);
        sealed class Band(float start,float end)
        {
            public readonly float Start=start;
            public float End=end;
            public readonly List<Pass> Signals=[];
        }
        readonly List<Band> bands=[];
        // First band whose exit has not been passed, independent of direction.
        int cursor;

        internal Journey(Leg[] legs){
            Legs=legs;train=legs[0].Line;offsets=new float[legs.Length];
            List<Pass> passes=[];
            for(int i=0;i<legs.Length;i++){
                var leg=legs[i];
                offsets[i]=Length;
                foreach(var signal in leg.Line.Sections){
                    if(signal.End<leg.Start || signal.Start>leg.Line.DistanceAt(leg.End))continue;
                    float shift=Length-leg.Start;
                    passes.Add(new(signal,shift+signal.Start,shift+signal.End));
                }
                Length+=leg.Span;
            }
            foreach(var pass in passes.OrderBy(p=>p.Start)){
                if(bands.Count==0 || pass.Start>bands[^1].End+4)bands.Add(new(pass.Start,pass.End));
                var zone=bands[^1];
                zone.End=Math.Max(zone.End,pass.End);
                zone.Signals.Add(pass);
            }
            // Preserve the straight, clear line's historic travel time.
            cruise=Range/MathF.Ceiling(Length/2);
            brake=train.Heavy?.35f:.6f; // blocks per half-second pulse squared
            Speed=train.ThroughTo==null?cruise:0;
        }

        internal System.Numerics.Vector3 Point(float along){
            int index=Array.BinarySearch(offsets,along);
            if(index<0)index=Math.Max(0,~index-1);
            var leg=Legs[index];
            return leg.Line.Along(leg.Start+along-offsets[index]);
        }

        internal bool Free=>Legs.All(l=>l.Line.Carrier==null);
        internal JourneySave Save(Dictionary<Route,int> ids)=>new(
            Legs.Select(l=>new RailLegSave(ids[l.Line],l.Begin,l.End)).ToArray(),Distance,Speed,
            bands.Select((band,index)=>(band,index)).Where(p=>p.band.Signals[0].Signal.Claim==train &&
                (Centre<p.band.Start || Centre>p.band.End)).Select(p=>p.index).ToArray());
        internal void Resume(JourneySave save){
            Distance=save.Position;Speed=save.Speed;
            if(!Free || Range<=0 || !float.IsFinite(Distance) || Distance<0 || Distance>Range ||
               !float.IsFinite(Speed) || Speed<0 || Speed>cruise || !Locate())
                throw new InvalidDataException("Invalid train position or traffic");
            foreach(int i in save.Approach){
                if((uint)i>=(uint)bands.Count)throw new InvalidDataException("Missing signal");
                var band=bands[i];
                float gap=train.Returning?Centre-band.End:band.Start-Centre;
                if(gap<=0 || gap>cruise+cruise*cruise/(2*brake)+.11f || !Book(band))
                    throw new InvalidDataException("Conflicting rail approach");
            }
            Start();
        }
        internal void Start(){
            train.Trip=this;
            foreach(var leg in Legs)leg.Line.Carrier=train;
            train.Notify?.Invoke();
        }
        internal void Finish(){
            foreach(var band in bands)Release(band);
            foreach(var leg in Legs)leg.Line.Carrier=null;
            train.Trip=null;
            train.Notify?.Invoke();
        }
        void Release(Band band){
            if(band.Signals[0].Signal.Claim!=train)return;
            foreach(var pass in band.Signals){
                if(pass.Signal.Claim!=train)continue;
                pass.Signal.Claim=null;
                pass.Signal.Inside=false;
            }
            train.Notify?.Invoke();
        }

        bool Book(Band band){
            if(band.Signals.Any(p=>p.Signal.BlockedFor(train)))return false;
            foreach(var p in band.Signals)p.Signal.Claim=train;
            train.Notify?.Invoke();
            return true;
        }

        // A chain is taken atomically. Release only when the centre has
        // passed the padded limit, in either direction, never on power loss.
        internal bool Locate(){
            while(cursor<bands.Count && Centre>bands[cursor].End)Release(bands[cursor++]);
            while(cursor>0 && Centre<=bands[cursor-1].End)cursor--;
            if(cursor==bands.Count)return true;
            var band=bands[cursor];
            if(Centre<band.Start){
                if(train.Returning)Release(band);
                return true;
            }
            if(band.Signals[0].Signal.Claim!=train && !Book(band))return false;
            foreach(var pass in band.Signals)
                pass.Signal.Inside=Centre>=pass.Start && Centre<=pass.End;
            return true;
        }

        // Stop in N pulses: v + (v - brake) + ... <= available distance.
        // Solving the discrete sum lets the last pulse land on the dock,
        // without an asymptotic crawl or a snap at the end.
        float StopSpeed(float room){
            int n=Math.Max(1,(int)MathF.Ceiling((MathF.Sqrt(1+8*room/brake)-1)*.5f));
            return room/n+brake*(n-1)*.5f;
        }

        internal bool Step(){
            bool back=train.Returning;
            float limit=back?Distance:Range-Distance;
            float requested=Math.Min(cruise,Speed+brake);
            if(train.ThroughTo!=null)requested=Math.Min(requested,StopSpeed(limit));
            float horizon=requested+requested*requested/(2*brake);
            Waiting=false;
            for(int i=back?cursor-1:cursor;(uint)i<bands.Count;i+=back?-1:1){
                var band=bands[i];
                float gap=back?Centre-band.End:band.Start-Centre;
                if(gap<=0 || band.Signals[0].Signal.Claim==train)continue;
                if(gap>horizon+.1f)break;
                if(Book(band))continue;
                float room=Math.Max(0,gap-.1f);
                requested=Math.Min(requested,room<.001f?0:StopSpeed(room));
                Waiting=true;
                break;
            }
            Speed=requested;
            float move=Math.Min(limit,Speed);
            Distance=move>=limit-.00001f?(back?0:Range):Distance+(back?-move:move);
            if(!Locate())throw new InvalidOperationException("Train passed its protected section");
            bool arrived=back?Distance==0:Distance==Range;
            if(arrived && train.ThroughTo!=null)Speed=0;
            return arrived;
        }
    }
}
