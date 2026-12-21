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

        readonly bool share;
        readonly Band? entrance,exit;
        bool Following=>entrance!=null;
        bool Shared(int i)=>share && i>0 && i<Legs.Length-1 && Legs[i].Begin==0 && Legs[i].End==Legs[i].Line.Last;
        internal Journey(Leg[] legs,bool allowSharing=true,bool allowFollowing=true){
            Legs=legs;train=legs[0].Line;offsets=new float[legs.Length];
            // The first and last legs are private berths. Sharing only full
            // intermediate lines leaves room for a return without reversing
            // onto a follower. A loop keeps its old exclusive reservation.
            share=allowSharing && legs.Length>2 && legs.Select(l=>l.Line).Distinct().Count()==legs.Length;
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
            void Add(Section signal,float at)=>passes.Add(new(signal,at+signal.Start,at+signal.End));
            void Group(){
                foreach(var pass in passes.OrderBy(p=>p.Start)){
                    if(bands.Count==0 || pass.Start>bands[^1].End+4)bands.Add(new(pass.Start,pass.End));
                    var zone=bands[^1];
                    zone.End=Math.Max(zone.End,pass.End);
                    zone.Signals.Add(pass);
                }
            }
            // An independent approach and exit must fit at both ends. If
            // either junction reaches a berth, keep the whole-line token.
            if(allowFollowing && legs.Length==3 && Shared(1) && legs[1].Line.AllowsFollowing()){
                var line=legs[1].Line;
                Add(line.Entrance,offsets[1]);Add(line.Exit,offsets[1]);Group();
                var first=bands.First(b=>b.Signals.Any(p=>p.Signal==line.Entrance));
                var last=bands.First(b=>b.Signals.Any(p=>p.Signal==line.Exit));
                float dock=(train.Heavy?train.HalfLength:0)+1;
                if(bands.IndexOf(last)==bands.IndexOf(first)+1 && first.Start>dock && last.End<Length-dock){
                    entrance=first;exit=last;
                }else{
                    bands.Clear();passes.RemoveRange(passes.Count-2,2);
                }
            }
            if(!Following){
                for(int i=1;i<legs.Length-1;i++)if(Shared(i))Add(legs[i].Line.SingleTrack,offsets[i]);
                Group();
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

        internal bool Free{
            get{
                for(int i=0;i<Legs.Length;i++){
                    var line=Legs[i].Line;
                    if(line.Carrier!=null || line!=train && !line.Home || line.ThroughUsers>0 && !Shared(i))return false;
                }
                return true;
            }
        }
        internal JourneySave Save(Dictionary<Route,int> ids)=>new(
            Legs.Select(l=>new RailLegSave(ids[l.Line],l.Begin,l.End)).ToArray(),Distance,Speed,
            bands.Select((band,index)=>(band,index)).Where(p=>p.band.Signals[0].Signal.Claim==train &&
                (Centre<p.band.Start || Centre>p.band.End)).Select(p=>p.index).ToArray(),share,Following);
        float ApproachLimit=>cruise+cruise*cruise/(2*brake)+.11f;
        internal void Resume(JourneySave save){
            Distance=save.Position;Speed=save.Speed;
            if(Following!=save.Following || !Free || Range<=0 || !float.IsFinite(Distance) || Distance<0 || Distance>Range ||
               !float.IsFinite(Speed) || Speed<0 || Speed>cruise || !Locate())
                throw new InvalidDataException("Invalid train position or traffic");
            foreach(int i in save.Approach){
                if((uint)i>=(uint)bands.Count)throw new InvalidDataException("Missing signal");
                var band=bands[i];
                float gap=train.Returning?Centre-band.End:band.Start-Centre;
                if(gap<=0 || gap>ApproachLimit || !Book(band))
                    throw new InvalidDataException("Conflicting rail approach");
            }
            if(OnTrunk && !CanJoin(true))throw new InvalidDataException("Conflicting trains on the shared line");
            Start();
        }
        internal void Start(){
            train.Trip=this;
            for(int i=0;i<Legs.Length;i++){
                if(Shared(i))(Legs[i].Line.Services??=[]).Add(this);
                else Legs[i].Line.Carrier=train;
            }
            train.Notify?.Invoke();
        }
        internal void Finish(){
            foreach(var band in bands)Release(band);
            DropLines();
            train.Trip=null;
            train.Notify?.Invoke();
        }
        void DropLines(){
            for(int i=0;i<Legs.Length;i++){
                if(Shared(i))Legs[i].Line.Services!.Remove(this);
                else Legs[i].Line.Carrier=null;
            }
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

        // Direction is held from the approach reservation until the rear
        // clears the far junction. A stopped locomotive stays in this set.
        bool OnTrunk=>Following && (Centre>=entrance!.Start && Centre<=exit!.End ||
            entrance!.Signals[0].Signal.Claim==train || exit!.Signals[0].Signal.Claim==train);
        float TrunkPosition=>Centre-offsets[1];
        bool CanJoin(bool loading=false){
            var line=Legs[1].Line;
            if(line.Whole?.Claim!=null)return false;
            if(line.Services!=null)foreach(var other in line.Services){
                if(other==this || !other.OnTrunk)continue;
                if(other.train.Returning!=train.Returning)return false;
                if(loading && Math.Abs(other.TrunkPosition-TrunkPosition)<line.Spacing-.001f)return false;
            }
            return true;
        }
        float RoomAhead(){
            var line=Legs[1].Line;
            float room=float.PositiveInfinity;
            if(line.Services!=null)foreach(var other in line.Services){
                if(other==this || !other.OnTrunk || other.train.Returning!=train.Returning)continue;
                float gap=other.TrunkPosition-TrunkPosition;
                if(train.Returning)gap=-gap;
                if(gap>0)room=Math.Min(room,Math.Max(0,gap-line.Spacing));
            }
            return room;
        }
        bool Book(Band band){
            if((band==entrance || band==exit) && !CanJoin())return false;
            foreach(var p in band.Signals){
                var line=p.Signal.Owner;
                if(p.Signal==line.Whole && line.Services!=null && line.Services.Any(s=>s.OnTrunk))return false;
            }
            if(band.Signals.Any(p=>p.Signal.BlockedFor(train)))return false;
            foreach(var p in band.Signals){
                p.Signal.Claim=train;
                p.Signal.Owner.CheckTraffic(this);
                foreach(var link in p.Signal.Links)link.Opposite.Zone.Owner.CheckTraffic(this);
            }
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

        internal bool CheckAhead=true;
        long checkedAt=-1;
        internal Journey Reconsider(Valley land){
            // Local services and returns follow their original line. Legacy
            // exclusive loops keep their old approach numbering as well.
            if(!CheckAhead || train.ThroughTo==null || train.Returning || OnTrunk || Distance>=Range || cursor>=bands.Count ||
                checkedAt==land.railChange || !share && Legs.Length>2)return this;
            checkedAt=land.railChange;
            bool blocked=false;
            float keep=Centre+train.HalfLength+.35f+Speed*Speed/(2*brake);
            for(int i=cursor;i<bands.Count;i++){
                var band=bands[i];
                if(band.Signals[0].Signal.Claim==train)keep=Math.Max(keep,band.End);
                else foreach(var pass in band.Signals)
                    if(pass.Signal.BlockedFor(train)){blocked=true;break;}
            }
            CheckAhead=blocked;
            if(!blocked || keep>=Length)return this;
            int index=Array.BinarySearch(offsets,keep);
            if(index<0)index=~index-1;
            float shift=Legs[index].Start-offsets[index];
            var start=new Continuation(Legs,index,keep+shift,Centre+shift);
            var path=land.FindPath(train.From,Target,true,true,start);
            if(path==null || path.SequenceEqual(Legs) || path.Select(l=>l.Line).Distinct().Count()!=path.Length)return this;
            var next=new Journey(path){Distance=Distance};
            if(next.OnTrunk || next.Range<=Distance || next.StopSpeed(next.Range-Distance)<Speed-brake)return this;
            // Compare before changing any reservations. A new branch can
            // merge two signal bands, even with the same physical approach.
            // Keep every granted band and refuse any new conflict under us.
            for(int i=cursor;i<bands.Count;i++){
                var old=bands[i];
                if(old.Signals[0].Signal.Claim!=train)continue;
                if(i>=next.bands.Count || old.Start-Centre>next.ApproachLimit ||
                    !old.Signals.SequenceEqual(next.bands[i].Signals))return this;
            }
            while(next.cursor<next.bands.Count && Centre>next.bands[next.cursor].End)next.cursor++;
            if(next.cursor<next.bands.Count && Centre>=next.bands[next.cursor].Start &&
                next.bands[next.cursor].Signals[0].Signal.Claim!=train)return this;
            next.Speed=Math.Min(Speed,next.cruise);
            // One synchronous pulse. Keep the signal claims in place while
            // transferring line use. No stock, clocks or world position move.
            DropLines();
            next.Start();
            next.CheckAhead=false;
            train.Mark(); // the same position now has a different fraction
            return next;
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
            float space=Following?RoomAhead():float.PositiveInfinity;
            if(space<=horizon+.1f){
                float safe=space<.001f?0:StopSpeed(space);
                if(safe<requested){requested=safe;Waiting=true;}
                horizon=Math.Min(horizon,space);
            }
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
