using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    bool staging;
    ConstructionGuide? workingGuide;
    ConstructionHelp? help;
    Valley.Unbuilt? assignment=>help?.Part;
    Valley? guideWorld;
    Cell guideEnd;
    bool guideChanged;
    string? fitProblem;
    int stillNeeded;
    void ResumeGuide(){
        if(Walker.Construction is not {} guide || guide.Resolve(journey!.Players) is not {} print)return;
        BeginPrint(print,true);
        if(printActor==Walker)WorkHere();
    }
    void WorkHere(){
        workingGuide=Walker.Construction;
        if(workingGuide is not {} guide || guide.Resolve(journey!.Players) is not {} plan){StopPrint();return;}
        guideEnd=guide.Origin+plan.Size(guide.Turn);
        guideWorld=Land;guideWorld.Changed+=CheckGuide;
        RefreshGuide();OutdoorAim();
    }
    // Queue one refresh for all edits in this footprint, outside Valley.Set.
    void CheckGuide(Cell at){
        if(workingGuide is not {} guide)return;
        var a=guide.Origin;
        if(at.X>=a.X && at.Y>=a.Y && at.Z>=a.Z && at.X<guideEnd.X && at.Y<guideEnd.Y && at.Z<guideEnd.Z)
            guideChanged=true;
    }
    void CancelHelp(){
        if(assignment!=null)Partner.ResetPath();
        help=null;
    }
    void StopBuilding(){
        if(guideWorld!=null)guideWorld.Changed-=CheckGuide;
        guideWorld=null;guideChanged=false;fitProblem=null;
        CancelHelp();workingGuide=null;staging=false;
        if(heldAction?.Work==WorkAction.Fit)heldAction=null;
    }
    void RefreshGuide(){
        guideChanged=false;fitProblem=null;
        if(workingGuide is not {} guide || guide.Resolve(journey!.Players) is not {} print)return;
        var left=Land.Remaining(journey.Players,guide).ToArray();
        stillNeeded=left.Length;
        if(stillNeeded==0){
            Walker.RemoveGuide();StopPrint();Changed();Notice("Structure complete");return;
        }
        TerrainView.BrushMarks(guide.Origin,guide.Origin+print.Size(guide.Turn)+new Cell(-1,-1,-1),null,
            missing:left,assigned:assignment?.At);
    }
    string GuideHint(){
        string modifier=keys["sneak"]==System.Windows.Input.Key.LeftCtrl?"Ctrl":keys["sneak"].ToString();
        if(assignment is {} part)return $"{CompanionName} · {Label(part.Kind)} · {modifier} + RMB cancel help · Esc pause";
        string help=!NeonSeat && Partner.Joined && !Partner.WaitHere?$" · {modifier} + RMB ask for help":"";
        return $"{stillNeeded} left · Hold RMB to fit{help} · Esc pause";
    }
    void FitNext(bool repeat=false){
        if(workingGuide is not {} guide || !PrintActive())return;
        if(assignment!=null){
            if(!repeat)Notice("Wait for your companion or cancel help");
            return;
        }
        string? failure=Land.NextFit(journey!.Players,Seat,false,out var part) ??
            Land.FitBlock(journey.Players,Seat,guide,part);
        if(failure!=null){
            if(!repeat || fitProblem!=failure)Notice(failure);
            if(guideChanged)RefreshGuide();
            fitProblem=failure;
            return;
        }
        toolHand.Start();Animate();FittedBlock();
    }
    void FittedBlock(){
        mapKey=null;Changed();DrawBelt();RefreshGuide();OutdoorAim();
    }
    void AskForHelp(){
        if(assignment!=null){
            CancelHelp();RefreshGuide();Notice("Help cancelled");return;
        }
        if(Land.NextFit(journey!.Players,Seat,true,out var part) is {} issue){Notice(issue);return;}
        Partner.ResetPath();help=new(workingGuide!,part);RefreshGuide();
        Notice($"{CompanionName} will fit one {Label(part.Kind)}"+(Walker.Creative?"":" from your bag"));
    }
    // A request lasts only while the player is present with the guide open.
    // No materials move until the companion gets a clear view of the target.
    bool AdvanceHelp(int ms){
        if(help is not {} task || workingGuide==null)return false;
        var part=task.Part;
        bool Stop(string message){
            CancelHelp();Notice(message);RefreshGuide();OutdoorAim();return true;
        }
        if(!PrintActive() || NeonSeat)return Stop("Help paused");
        bool swinging=task.Swinging;
        bool done=task.Advance(Land,journey!.Players,ms,out var error);
        if(task.Swinging && !swinging){
            companyTool??=new();companyTool.Equip(Tile.BuilderHammer);companyTool.Start();
        }
        if(!done)return true;
        if(error!=null)return Stop(error);
        CancelHelp();FittedBlock();
        if(workingGuide!=null)Notice($"{CompanionName} fitted one {Label(part.Kind)}");
        return true;
    }
}
