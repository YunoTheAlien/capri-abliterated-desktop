namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // The train map's planner, by the junction rule: a follower before each
    // junction, a regular post after it, and room for a whole train past each
    // exit. A leg used Out gets the right-hand posts, In the left, Both both.
    // The scale is one train: the line's own unless another length is given.
    public enum LegUse { Out, In, Both }
    public readonly record struct PostPlan(Route Line,float Along,FittingKind Kind);
    public readonly record struct ShortGap(Route Line,float From,float To);

    public (List<PostPlan> Posts,List<ShortGap> Gaps) PlanSignals(Route line,LegUse use=LegUse.Both,float trainLength=0){
        List<PostPlan> posts=[];
        List<ShortGap> gaps=[];
        if(!line.Rail || !HasRoute(line) || !Enum.IsDefined(use) || !float.IsFinite(trainLength))return (posts,gaps);
        float train=trainLength>0?trainLength:2*line.HalfLength;
        var zones=line.Sections.Select(s=>(Start:Math.Max(0,s.Start),End:Math.Min(line.Length,s.End))).OrderBy(z=>z.Start).ToList();
        void Add(float at,FittingKind kind){
            if(at<1 || at>line.Length-1)return;
            if(zones.Any(z=>at>=z.Start && at<=z.End))return;
            if(line.Extras.Any(m=>m.Part.Kind==kind && Math.Abs(m.Part.Along-at)<1.25f) ||
               posts.Any(p=>p.Kind==kind && Math.Abs(p.Along-at)<1.25f))return;
            posts.Add(new(line,at,kind));
        }
        for(int k=0;k<zones.Count;k++){
            var zone=zones[k];
            if(use!=LegUse.In){
                Add(zone.Start-1,FittingKind.Follower);
                float exit=zone.End+.5f;
                Add(exit,FittingKind.Signal);
                float next=k+1<zones.Count?zones[k+1].Start:line.Length;
                if(next-exit<train)gaps.Add(new(line,zone.End,next));
            }
            if(use!=LegUse.Out){
                Add(zone.End+1,FittingKind.FollowerReturn);
                float exit=zone.Start-.5f;
                Add(exit,FittingKind.Return);
                float previous=k>0?zones[k-1].End:0;
                if(exit-previous<train)gaps.Add(new(line,previous,zone.Start));
            }
        }
        return (posts,gaps);
    }

    // Set signals: place every planned post that fits. Returns how many went in.
    public int PlaceSignals(Route line,LegUse use=LegUse.Both,float trainLength=0){
        int placed=0;
        foreach(var post in PlanSignals(line,use,trainLength).Posts)
            if(FitRail(line,new(post.Along,post.Kind))==null)placed++;
        return placed;
    }
}
