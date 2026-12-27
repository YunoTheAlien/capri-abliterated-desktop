namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // Indices refer only to this snapshot. No train ID or computed lock is
    // authoritative: recheck the directed joins and swept areas on load.
    public sealed record RailLegSave(int Line,int Begin,int End);
    public sealed record JourneySave(RailLegSave[] Legs,float Position,float Speed,int[] Approach,bool Shared=false,bool Following=false,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        bool Onward=false);

    void RestoreTraffic(RouteSave[] saved){
        var lines=saved.Select(RestoreRoute).ToArray();
        if(routes.Count!=stops.Count)throw new InvalidDataException("Missing train");
        foreach(var group in stops.Values)
            if(group[0].Fleet && group.Count<2 || group.Any(r=>r.Fleet!=group[0].Fleet))
                throw new InvalidDataException("Invalid fleet at loading chest");
        for(int i=0;i<lines.Length;i++){
            var source=lines[i];var data=saved[i];
            if(data.Destination is Cell target){
                if(source.Siding && !source.Fleet || !source.Rail || target==source.From || !destinations.ContainsKey(target))
                    throw new InvalidDataException("Invalid through destination");
                if(source.Fleet)source.ThroughTo=target;
                else foreach(var line in stops[source.From])line.ThroughTo=target;
            }
            if(data.Station is string station){
                if(data.Destination!=null || source.Siding && !source.Fleet || !source.Rail || CleanStationName(station)!=station)
                    throw new InvalidDataException("Invalid station order");
                foreach(var line in source.Fleet?[source]:stops[source.From]){line.ThroughName=station;line.RoundRobin=data.RoundRobin;}
            }
            if(data.Via is string queue){
                if(data.Station is not string named || source.Fleet || CleanStationName(queue)!=queue ||
                   string.Equals(queue,named,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Invalid queue order");
                foreach(var line in stops[source.From])line.Via=queue;
            }
            if(data.Group is string group){
                if(source.Fleet || CleanStationName(group)!=group)throw new InvalidDataException("Invalid train group");
                foreach(var line in stops[source.From])line.Group=group;
            }
            if(data.QueuedStops is {} pending){
                if(!source.Rail || source.Siding && !source.Fleet || (pending.Length==0?data.Schedule==null:!ValidStops(pending,source.From)))
                    throw new InvalidDataException("Invalid queued orders");
                source.QueuedStops=pending;
            }
            if(data.Schedule is {} schedule){
                RestoreSchedule(source,schedule,lines,data);
                continue;
            }
            if(data.Journey is {} motion){
                if(source.Home || !source.Rail || motion.Legs==null || motion.Legs.Length==0 ||
                    motion.Legs.Length>lines.Length*33 || motion.Approach==null)
                    throw new InvalidDataException("Invalid train");
                Leg[] legs=new Leg[motion.Legs.Length];
                for(int n=0;n<legs.Length;n++){
                    var leg=motion.Legs[n];
                    if(leg==null || (uint)leg.Line>=(uint)lines.Length || leg.Begin<0 ||
                        leg.End<=leg.Begin || leg.End>lines[leg.Line].Last)
                        throw new InvalidDataException("Invalid rail span");
                    var line=lines[leg.Line];
                    if(n==0?line!=source || leg.Begin!=0:
                        !Turns(legs[n-1].Line).Contains(new(legs[n-1].End,line,leg.Begin)))
                        throw new InvalidDataException("Disconnected rails");
                    legs[n]=new(line,leg.Begin,leg.End);
                }

                // Home forward by another way: the last leg ends at the loading chest.
                if(motion.Onward){
                    if(legs[^1].End!=legs[^1].Line.Last || legs[^1].Line.To!=source.From || !source.Returning || motion.Following)
                        throw new InvalidDataException("Invalid way home");
                }else if(legs[^1].End!=legs[^1].Line.Last || (data.Station is string bound?!string.Equals(StationName(legs[^1].Line.To),bound,StringComparison.OrdinalIgnoreCase) &&
                    !(data.Via is string spot && string.Equals(StationName(legs[^1].Line.To),spot,StringComparison.OrdinalIgnoreCase)):
                    legs[^1].Line.To!=(data.Destination??source.To)) || data.Destination==null && data.Station==null && legs.Length!=1)
                    throw new InvalidDataException("Invalid freight destination");
                // Old saves index approach bands without the trunk signal.
                new Journey(legs,motion.Shared,motion.Following,motion.Onward).Resume(motion);
            }else if(!source.Home && source.Rail){
                if(data.Destination!=null || data.Station!=null)throw new InvalidDataException("Through train has no itinerary");
                // Legacy saves use only the travel clock. Recover the exact
                // position, then re-establish occupied sections before play.
                if(source.Sections.Count==0)continue;
                var trip=new Journey([new(source,0,source.Last)]);
                trip.Distance=source.CartPosition*trip.Range;
                if(!trip.Free || !trip.Locate())throw new InvalidDataException("Conflicting rail occupancy");
                trip.Start();
            }
        }
        RestoreCabs(lines,saved);
    }
}
