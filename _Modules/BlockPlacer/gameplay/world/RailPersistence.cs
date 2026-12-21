namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // Indices refer only to this snapshot. No train ID or computed lock is
    // authoritative: recheck the directed joins and swept areas on load.
    public sealed record RailLegSave(int Line,int Begin,int End);
    public sealed record JourneySave(RailLegSave[] Legs,float Position,float Speed,int[] Approach,bool Shared=false,bool Following=false);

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

                if(legs[^1].End!=legs[^1].Line.Last || legs[^1].Line.To!=(data.Destination??source.To) ||
                    data.Destination==null && legs.Length!=1)
                    throw new InvalidDataException("Invalid freight destination");
                // Old saves index approach bands without the trunk signal.
                new Journey(legs,motion.Shared,motion.Following).Resume(motion);
            }else if(!source.Home && source.Rail){
                if(data.Destination!=null)throw new InvalidDataException("Through train has no itinerary");
                // Legacy saves use only the travel clock. Recover the exact
                // position, then re-establish occupied sections before play.
                if(source.Sections.Count==0)continue;
                var trip=new Journey([new(source,0,source.Last)]);
                trip.Distance=source.CartPosition*trip.Range;
                if(!trip.Free || !trip.Locate())throw new InvalidDataException("Conflicting rail occupancy");
                trip.Start();
            }
        }
    }
}
