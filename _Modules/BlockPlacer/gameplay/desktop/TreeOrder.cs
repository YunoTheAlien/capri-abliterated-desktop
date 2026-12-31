using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    TreeHelp? treeWork,previousTree;
    long exampleUntil;

    bool CanTeachTree=>treeWork is {Stalled:true} && treeLand==journey?.Land &&
        Environment.TickCount64<exampleUntil && TreePlay() && treeWork.CanReview(journey!);

    string TreeOptions(){
        if(TreeHelpActive)return "";
        string forget=previousTree!=null || treeWork is {HasExample:true}?
            "\tforget=forget the tree example|forget that spot":"";
        if(!CanTeachTree)return forget;
        if(treeWork!.HasExample)return forget+"\tpractice=cut/chop it down|cut/chop it from there|cut/chop it down now|go ahead and cut/chop it down"+
            "|try that spot|try from there|chop from there|try the spot i showed you"+
            "\trevise=stand here instead|use this spot instead\treject=wrong spot|not there";
        return forget+"\tdemo=stand where i'm standing|stand where i am|cut/chop it from here"+
            "|learn this spot|this is where to stand|watch where i'm standing|use my position as an example"+
            (previousTree==null || treeWork.NeedsNewPosition?"":"\trecall=use the last tree example|remember the spot i showed you");
    }

    string TeachTree(string verb){
        if(verb=="forget" && !TreeHelpActive){
            previousTree?.ForgetExample();
            previousTree=null;
            if(treeWork is {HasExample:true})ClearTreeHelpResult();
            return "idle\tI cleared the tree example.";
        }
        if(!CanTeachTree)return "";
        var job=treeWork!;
        if(verb is "reject" or "revise"){
            if(!job.CorrectPosition(journey!,treeOrder,verb=="revise",out var fresh))return "";
            treeOrder=fresh;
            return "stalled\t"+(job.HasExample?ExampleStatus:CorrectionStatus)+"\t@work="+fresh.ToString("N");
        }
        if(verb=="practice"){
            if(!job.HasExample)return "";
            bool started=job.RequestPosition(journey!,treeOrder,out var next);
            treeOrder=next;
            if(!started)return "blocked\tI couldn't start from there. Step clear and ask me to cut it down again.";
            return "busy\t"+job.Status+"\t@work="+treeOrder.ToString("N");
        }
        if(job.HasExample)return "";
        Guid key=Guid.NewGuid();
        if(verb=="recall"){
            if(previousTree==null)return "";
            if(!job.OfferPrevious(journey!,previousTree,key))
                return "blocked\tThe previous position doesn't fit this tree.";
        }else if(verb!="demo" || !job.ShowPosition(journey!,key))
            return "blocked\tStand on safe ground and aim at the base of the same tree so I can see the example.";
        treeOrder=key;
        if(!job.NeedsNewPosition)exampleUntil=Environment.TickCount64+90000;
        return "stalled\t"+(verb=="recall"?"I can use the same approach here. Step clear and tell me when to cut it down.":ExampleStatus)+"\t@work="+key.ToString("N");
    }

    const string CorrectionStatus="I dropped that spot. Can you stand in a better spot and aim at the trunk base?";
    const string ExampleStatus="Spot noted. Step clear and tell me to cut it down.";
    Guid treeOrder;
    Valley? treeLand;
    string? treeProblem;
    internal bool TreeHelpActive=>treeLand==journey?.Land && treeWork is {Active:true};
    internal bool TreeHelpCompleted=>treeLand==journey?.Land && treeWork is {Completed:true};
    internal string? TreeHelpStatus=>treeLand==journey?.Land?treeWork?.Status??treeProblem:null;

    bool TreePlay()=>SoloRiverside && State==(Page.Play,true) && IsActive && IsVisible && IsEnabled &&
        !NeonSeat && assignment==null && gardenHelp==null && Partner.Joined && !Partner.WaitHere;

    internal void CancelTreeHelp(){
        if(treeWork is not {Active:true} job)return;
        job.Cancel();
        companyTool?.Reset();
        Deactivated-=TreeLostFocus;
    }
    void TreeLostFocus(object? sender,EventArgs args){
        if(treeWork is {Stalled:true})ClearTreeHelpResult();
        else CancelTreeHelp();
    }
    internal void ClearTreeHelpResult(){
        if(TreeHelpActive)return;
        Deactivated-=TreeLostFocus;
        treeLand=null;treeWork=null;treeProblem=null;treeOrder=Guid.Empty;exampleUntil=0;
    }
    internal string RequestTreeHelp(bool requireAim=false,bool gather=false,bool looseOnly=false){
        if(TreeHelpActive)return treeWork!.Status;
        ClearTreeHelpResult();
        treeLand=journey?.Land;
        if(!TreePlay())return treeProblem="I need to be following you and free to help in solo play.";
        treeProblem=gather?TreeHelp.Gather(journey!,out treeWork,looseOnly):TreeHelp.Request(journey!,out treeWork,requireAim);
        if(treeProblem!=null)return treeProblem;
        treeOrder=Guid.NewGuid();
        Deactivated+=TreeLostFocus;
        Changed();
        return treeWork!.Status;
    }

    bool AdvanceTreeHelp(int ms){
        if(treeWork is not {Active:true} job)return false;
        int cuts=job.Cut;
        var target=job.Target;
        var kind=Land.Block(target);
        if(job.Advance(journey!,ms)){
            if(job.Cut>cuts && Partner.Particles)TerrainView.BreakChips(target,kind);
            mapKey=null;
            Changed();
            OutdoorAim();
        }
        if(!job.Active){
            if(!job.Stalled)Deactivated-=TreeLostFocus;
            if(job.VerifiedExample)previousTree=job;
            if(job.Stalled)exampleUntil=Environment.TickCount64+90000;
            Notice(job.Stalled?"Show me where to stand by aiming at the base of the trunk.":job.Status);
        }
        return true;
    }
}
