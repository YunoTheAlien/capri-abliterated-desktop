namespace BlockPlacer.Gameplay;

public sealed record CaptureCursor(long Token,int Height,Cell? First)
{
    public Cell Corner(Cell target)=>Height==0?target:
        target with{Y=First is {} a?a.Y+Height-1:target.Y+1};
}

public sealed partial class StockRoom
{
    sealed partial class Building
    {
        public CaptureCursor? Capture;
        StructurePrint? Original,Draft;

        static PlayResult Reject(string reason)=>new(PlayStatus.Blocked,Message:reason);
        static PlayResult Accepted()=>new(PlayStatus.Applied);
        PlayResult Pin(int height,Cell? first){
            Token=Interlocked.Increment(ref serial);
            Capture=new(Token,height,first);
            return Accepted();
        }
        PlayResult Show(StructurePrint plan){
            Capture=null;Original??=plan;Draft=plan;
            Token=Interlocked.Increment(ref serial);Offset=0;
            return Accepted();
        }
        public PlayResult Copy(ExplorerState actor,StructurePrint source){
            if(actor.Prints.Count>=StructurePrint.Limit)return Reject("Blueprint library full");
            return Show(source with{Name=actor.CopyName(source.Name)});
        }
        public PlayResult Edit(Valley land,ExplorerState actor,GuideOrder order){
            if(order.Action==GuideAction.BeginCapture){
                if(!actor.Creative || order.Index is <0 or >24)return Reject("Use Creative and choose up to 24 layers.");
                if(actor.Prints.Count>=StructurePrint.Limit)return Reject("Blueprint library full");
                return Pin(order.Index,null);
            }
            if(order.Token!=Token)return Reject("The selection changed.");
            if(Capture is {} pick){
                if(order.Action==GuideAction.UndoCorner){
                    if(pick.First!=null)return Pin(pick.Height,null);
                    Capture=null;return Accepted();
                }
                if(order.Action!=GuideAction.PickCorner || actor.Trace(land) is not {} hit)
                    return Reject("Aim at a nearby block.");
                var at=pick.Corner(hit.Target);
                if(!Valley.Inside(at))return Reject("Outside the world.");
                if(pick.First is not {} start)return Pin(pick.Height,at);
                if(land.CapturePrint(actor,start,at,out var plan) is {} issue)return Reject(issue);
                return Show(plan!);
            }
            if(Draft is not {} draft)return Reject("Open a draft first.");
            if(order.Action==GuideAction.DiscardDraft){Draft=Original=null;return Accepted();}
            if(Offset<draft.Blocks.Length)return Reject("Wait for the preview.");
            switch(order.Action){
                case GuideAction.SaveDraft:
                    if(order.Name==null || !Valley.ValidLabel(order.Name))return Reject("Choose a name up to 24 characters");
                    if(actor.SavePrint(draft with{Name=order.Name}) is {} issue)return Reject(issue);
                    Draft=Original=null;
                    return Accepted();
                case GuideAction.ResetDraft:return Show(Original!);
                case GuideAction.TurnDraft:return Show(draft.TurnRight());
                case GuideAction.MirrorDraft:return Show(draft.Mirror());
                case GuideAction.ReplaceMaterial:
                    if(draft.Replace(order.From,order.To) is {} changed)return Show(changed);
                    return Reject("Choose a different building material.");
                default:return Reject("Choose a draft action.");
            }
        }
    }
}
