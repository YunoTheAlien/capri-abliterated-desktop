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
        // Home forward by another way past the far stop: never backs.
        internal readonly bool Onward;
        internal bool Back=>!Onward && train.Returning;
        // A one-way line cannot be run backwards.
        internal bool Reversible=>Legs.All(l=>l.Line.RunsBack);
        readonly float[] offsets;
        internal readonly float Length;
        readonly float cruise,brake;
        internal float Distance,Speed;
        internal bool Waiting;
        // What the last pulse held it for, while Waiting.
        internal TrainWait Held;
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
        internal Journey(Leg[] legs,bool allowSharing=true,bool allowFollowing=true,bool onward=false,float? pace=null){
            Legs=legs;train=legs[0].Line;Onward=onward;offsets=new float[legs.Length];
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
                    if(bands.Count==0 || pass.Start>bands[^1].End+4 ||
                        pass.Signal.BlockEntry && bands[^1].End<=pass.Start)bands.Add(new(pass.Start,pass.End));
                    var zone=bands[^1];
                    zone.End=Math.Max(zone.End,pass.End);
                    zone.Signals.Add(pass);
                }
            }
            // An independent approach and exit must fit at both ends. If
            // either junction reaches a berth, keep the whole-line token.
            if(allowFollowing && legs.Length==3 && Shared(1) && !legs[1].Line.Circuit && legs[1].Line.AllowsFollowing()){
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
                for(int i=1;i<legs.Length-1;i++)if(Shared(i)){
                    var line=legs[i].Line;
                    // A regular post on clear one-way track separates consecutive
                    // reservations. Junctions on either side stay indivisible.
                    if(line.Blocks.Count!=0){
                        foreach(var block in line.Blocks)Add(block,offsets[i]);
                    }else Add(line.SingleTrack,offsets[i]);
                }
                Group();
            }
            // Preserve the straight, clear line's historic travel time.
            cruise=Range/MathF.Ceiling(Length/(pace??train.Pace));
            brake=train.Heavy?.35f:.6f; // blocks per half-second pulse squared
            Speed=train.Bound?0:cruise;
        }

        internal System.Numerics.Vector3 Point(float along){
            int index=Array.BinarySearch(offsets,along);
            if(index<0)index=Math.Max(0,~index-1);
            var leg=Legs[index];
            return leg.Line.Along(leg.Start+along-offsets[index]);
        }

        // Convert this consist's occupied interval into the coordinates of
        // the requested leg, including the overhang across a join.
        internal bool Covers(Route line,float low,float high){
            if(train.Manual!=null)return false;
            for(int i=0;i<Legs.Length;i++){
                var leg=Legs[i];
                if(leg.Line!=line)continue;
                float left=Math.Max(low,leg.Start),right=Math.Min(high,line.DistanceAt(leg.End));
                if(right<=left)continue;
                float centre=Centre-offsets[i]+leg.Start;
                if(centre+train.HalfLength>=left && centre-train.HalfLength<=right)return true;
            }
            return false;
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
                (Centre<p.band.Start || Centre>p.band.End)).Select(p=>p.index).ToArray(),share,Following,Onward);
        float ApproachLimit=>cruise+cruise*cruise/(2*brake)+.11f;
        internal void Resume(JourneySave save){
            Distance=save.Position;Speed=save.Speed;
            if(Following!=save.Following || !Free || Range<=0 || !float.IsFinite(Distance) || Distance<0 || Distance>Range ||
               !float.IsFinite(Speed) || Speed<0 || Speed>cruise || !Locate())
                throw new InvalidDataException("Invalid train position or traffic");
            foreach(int i in save.Approach){
                if((uint)i>=(uint)bands.Count)throw new InvalidDataException("Missing signal");
                var band=bands[i];
                float gap=Back?Centre-band.End:band.Start-Centre;
                // The train may have booked the crossing at a follower well before
                // reaching the junction. Still reconstruct the post and recheck each claim.
                float limit=ApproachLimit+(train.Circuit?train.Spacing:0);
                if(gap>limit && Follower(i,Back,true) is float post)
                    limit+=train.HalfLength+(Back?post-band.End:band.Start-post);
                if(gap<=0 || gap>limit || !Book(band))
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
        internal bool OnTrunk=>Following && (Centre>=entrance!.Start && Centre<=exit!.End ||
            entrance!.Signals[0].Signal.Claim==train || exit!.Signals[0].Signal.Claim==train);
        internal float TrunkPosition=>Centre-offsets[1];
        internal Route Train=>train;
        bool CanJoin(bool loading=false){
            var line=Legs[1].Line;
            if(line.Whole?.Claim!=null)return false;
            if(line.Services!=null)foreach(var other in line.Services){
                if(other==this || !other.OnTrunk)continue;
                if(other.Back!=Back)return false;
                if(loading && Math.Abs(other.TrunkPosition-TrunkPosition)<line.Spacing-.001f)return false;
            }
            return true;
        }
        float RoomAhead(){
            var line=Legs[1].Line;
            float room=float.PositiveInfinity;
            if(line.Services!=null)foreach(var other in line.Services){
                if(other==this || !other.OnTrunk || other.Back!=Back)continue;
                float gap=other.TrunkPosition-TrunkPosition;
                if(Back)gap=-gap;
                if(gap<=0)continue;
                room=Math.Min(room,Math.Max(0,gap-line.Spacing));
                // Regular signals split the line into blocks, one train each.
                // Hold at the post that opens the block holding the leader's tail.
                if(line.BlockPost(TrunkPosition+gap*Ahead-other.train.HalfLength*Ahead,Back) is float post){
                    float nose=TrunkPosition+train.HalfLength*Ahead;
                    float toPost=(post-nose)*Ahead-.1f;
                    if(toPost>-.001f)room=Math.Min(room,Math.Max(0,toPost));
                }
            }
            return room;
        }
        float Ahead=>Back?-1:1;

        // The nearest follower facing the way of travel between the nose and
        // band i, in journey distance. Null when none guards that band.
        float? Follower(int i,bool back,bool includePassed=false){
            var band=bands[i];
            float nose=Centre+(back?-train.HalfLength:train.HalfLength);
            float before=back?(i+1<bands.Count?bands[i+1].Start:float.PositiveInfinity):(i>0?bands[i-1].End:float.NegativeInfinity);
            var kind=back?FittingKind.FollowerReturn:FittingKind.Follower;
            float? found=null;
            for(int l=0;l<Legs.Length;l++){
                var leg=Legs[l];
                float end=leg.Line.DistanceAt(leg.End);
                foreach(var mount in leg.Line.Extras){
                    if(mount.Part.Kind!=kind || mount.Part.Along<leg.Start || mount.Part.Along>end)continue;
                    float at=offsets[l]+mount.Part.Along-leg.Start;
                    if(back?at>band.End && at<before && (includePassed || at<nose+.001f) && (found==null || at<found):
                        at<band.Start && at>before && (includePassed || at>nose-.001f) && (found==null || at>found))found=at;
                }
            }
            return found;
        }

        // Past the band onto a shared line, a whole train must fit behind
        // the service ahead, so this train never stops inside the junction.
        bool ExitClear(Band band){
            bool onto=band==(Back?exit:entrance);
            if(!onto)return true;
            var line=Legs[1].Line;
            float clear=Back?line.Exit.Start-train.HalfLength:line.Entrance.End+train.HalfLength;
            if(line.Services!=null)foreach(var other in line.Services){
                if(other==this || !other.OnTrunk || other.Back!=Back ||
                   (other.TrunkPosition-TrunkPosition)*Ahead<=0)continue;
                float gap=(other.TrunkPosition-clear)*Ahead;
                if(gap>-line.Spacing && gap<line.Spacing)return false;
            }
            return true;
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
                if(Back)Release(band);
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
            if(!CheckAhead || !train.Bound || train.Returning || OnTrunk || Distance>=Range || cursor>=bands.Count ||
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

        // Whether this train will still pass a chest's dock: a train that backs
        // home passes every dock on its way again; one going round only those ahead.
        internal bool Passes(Cell at){
            for(int i=0;i<Legs.Length;i++){
                var leg=Legs[i];
                bool start=leg.Begin==0 && leg.Line.From==at,end=leg.End==leg.Line.Last && leg.Line.To==at;
                if(!start && !end)continue;
                if(!Onward || (end?offsets[i]+leg.Span:offsets[i])>Centre-train.HalfLength)return true;
            }
            return false;
        }

        // Carry on past the far stop along path and home, the same train
        // with the same claims. Null leaves this journey as it was.
        internal Journey? Onwards(Leg[] path,bool home=true){
            var next=new Journey([..Legs,..path],share,false,home){Distance=Distance,Speed=0};
            if(next.Range<=Distance || next.Legs.Select(l=>l.Line).Distinct().Count()!=next.Legs.Length)return null;
            DropLines();
            next.Start();
            if(next.Locate()){train.Mark();return next;}
            next.DropLines();
            Start();
            return null;
        }

        // Stop in N pulses: v + (v - brake) + ... <= available distance.
        // Solving the discrete sum lets the last pulse land on the dock,
        // without an asymptotic crawl or a snap at the end.
        float StopSpeed(float room){
            int n=Math.Max(1,(int)MathF.Ceiling((MathF.Sqrt(1+8*room/brake)-1)*.5f));
            return room/n+brake*(n-1)*.5f;
        }

        internal bool Step(){
            bool back=Back;
            float limit=back?Distance:Range-Distance;
            // Posts can change after the itinerary has been reserved.
            for(int i=0;i<Legs.Length;i++){
                if(back?offsets[i]>=Centre:offsets[i]+Legs[i].Span<=Centre)continue;
                if(back?Legs[i].Line.RunsBack:Legs[i].Line.RunsForward)continue;
                Waiting=true;Held=back?TrainWait.WayRound:TrainWait.NoRoute;Speed=0;
                return false;
            }
            float requested=Math.Min(cruise,Speed+brake);
            if(train.Bound)requested=Math.Min(requested,StopSpeed(limit));
            float horizon=requested+requested*requested/(2*brake);
            Waiting=false;Held=TrainWait.None;
            float space=Following?RoomAhead():float.PositiveInfinity;
            if(space<=horizon+.1f){
                float safe=space<.001f?0:StopSpeed(space);
                if(safe<requested){requested=safe;Waiting=true;Held=TrainWait.Block;}
                horizon=Math.Min(horizon,space);
            }
            for(int i=back?cursor-1:cursor;(uint)i<bands.Count;i+=back?-1:1){
                var band=bands[i];
                float gap=back?Centre-band.End:band.Start-Centre;
                if(gap<=0 || band.Signals[0].Signal.Claim==train)continue;
                // A follower before the band moves the stop back to its post,
                // and only lets the train on once it can clear the whole band.
                float? follower=Follower(i,back);
                float stop=follower is float post?(back?Centre-train.HalfLength-post:post-Centre-train.HalfLength)-.1f:gap-.1f;
                if(train.Circuit && band.Signals[0].Signal.BlockEntry)
                    stop=Math.Min(stop,gap-train.Spacing);
                if(stop+.1f>horizon+.1f)break;
                if((follower==null || ExitClear(band)) && Book(band))continue;
                float room=Math.Max(0,stop);
                requested=Math.Min(requested,room<.001f?0:StopSpeed(room));
                Waiting=true;Held=follower!=null?TrainWait.Junction:TrainWait.Signal;
                break;
            }
            Speed=requested;
            float start=Distance;
            float move=Math.Min(Math.Min(limit,Speed),(float)train.TotalRange);
            Distance=move>=limit-.00001f?(back?0:Range):Distance+(back?-move:move);
            train.Burn(Distance-start);
            if(!Locate())throw new InvalidOperationException("Train passed its protected section");
            bool arrived=back?Distance==0:Distance==Range;
            if(arrived && train.Bound)Speed=0;
            return arrived;
        }
    }
}
