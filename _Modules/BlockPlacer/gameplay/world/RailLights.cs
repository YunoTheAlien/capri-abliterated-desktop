namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public readonly record struct RailHead(float Along,bool Back,Section? Zone,Mount? Mount){
        public bool Chain=>Mount?.Part.Kind is FittingKind.Follower or FittingKind.FollowerReturn;
    }

    public sealed partial class Route
    {
        // The installed head owns its approach. Do not draw another mast at
        // the same junction or an extra starter on every branch of a relay.
        public IEnumerable<RailHead> SignalHeads(){
            bool Near(float at,bool back)=>Extras.Any(m=>m.Part.Kind!=FittingKind.Pylon &&
                LeftPost(m.Part.Kind)==back && Math.Abs(m.Part.Along-at)<Spacing);
            var mounted=Extras.Where(m=>m.Part.Kind!=FittingKind.Pylon).Select(InstalledHead).ToArray();
            if(RunsForward && !Relay && !Near(0,false) && !Sections.Any(s=>s.Start>0 && s.Start<Spacing))
                // The heavy mast is three blocks to the right. Clear both
                // platform sockets, keeping the same approach reservation.
                yield return new(Heavy?2.25f:0,false,null,null);
            foreach(var head in mounted)yield return head;
            foreach(var zone in Sections){
                if(RunsForward && zone.Start>1.5f && !Near(zone.Start,false) &&
                    !mounted.Any(m=>!m.Back && m.Zone==zone))yield return new(zone.Start,false,zone,null);
                if(RunsBack && zone.End<Length-1.5f && !Near(zone.End,true) &&
                    !mounted.Any(m=>m.Back && m.Zone==zone))yield return new(zone.End,true,zone,null);
            }
        }

        public RailHead InstalledHead(Mount m){
            float at=m.Part.Along;
            bool back=LeftPost(m.Part.Kind);
            var zone=back?Sections.LastOrDefault(s=>s.Start<=at):Sections.FirstOrDefault(s=>s.End>=at);
            return new(at,back,zone,m);
        }

        internal Dictionary<RailHead,RailLight>? DisplayHeads;
        public RailLight HeadAspect(RailHead head,TrainPose pose){
            if(DisplayHeads!=null && DisplayHeads.TryGetValue(head,out var shown))return shown;
            float at=head.Along;
            // A held starter remains Stop even as a committed service clears it.
            if(!head.Back && pose.Signal==RailLight.Stop &&
                (at==0 || !Relay && at<Spacing && !Extras.Any(m=>m.Part.Kind!=FittingKind.Pylon &&
                    !LeftPost(m.Part.Kind) && m.Part.Along<at)))return RailLight.Stop;
            float end=head.Back?0:Length;
            foreach(var other in Extras){
                var part=other.Part;
                if(part.Kind==FittingKind.Pylon || LeftPost(part.Kind)!=head.Back)continue;
                if(head.Back?part.Along<at && part.Along>end:part.Along>at && part.Along<end)end=part.Along;
            }
            float low=Math.Min(at,end),high=Math.Max(at,end);
            // Occupancy overrides an advance reservation, including while the
            // nose crosses the post and until the rear has passed the next one.
            if(Visitors!=null)foreach(var engine in Visitors){
                float atCab=engine.Manual!.Here.At;
                if(atCab+HalfLength>=low && atCab-HalfLength<=high)return RailLight.Occupied;
            }
            if(Carrier?.Trip is {} trip && trip.Covers(this,low,high))return RailLight.Occupied;
            if(Services!=null)foreach(var service in Services)
                if(service.Covers(this,low,high))return RailLight.Occupied;
            if(Manual==null && Trip==null && !pose.Stabled && (!Home || DisplayTrain!=null && pose.Signal!=RailLight.Clear) &&
                pose.Along+HalfLength>=low && pose.Along-HalfLength<=high)return RailLight.Occupied;
            var aspect=head.Mount==null?null:PostAspect(head.Mount);
            if(aspect!=null)return aspect.Value;
            if(head.Zone is {} zone && (head.Back?zone.End>=end:zone.Start<=end))
                return zone.Aspect(head.Back);
            return RailLight.Clear;
        }
    }
}
