using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    ExplorerState? printActor;
    int captureHeight;
    StructurePrint? placingPrint;
    Cell? printPin,printHover;
    Valley.BrushStroke? projection;
    void BeginPrint(StructurePrint? print,bool staged=false){
        if(print==null && !Walker.Creative || !CanBind(Tile.BuilderHammer))return;
        StartPlacement();
        printActor=Walker;placingPrint=print;draftPrint=null;staging=staged;OutdoorAim();
    }
    void StopPrint(){
        StopBuilding();
        printActor=null;placingPrint=null;projection=null;printPin=printHover=null;
        TerrainView.BrushMarks(null,null,null);
    }
    bool PrintActive()=>printActor==Walker && Walker.Held()==Tile.BuilderHammer && (placingPrint!=null || Walker.Creative);
    Cell? PrintPoint(Contact? hit){
        if(hit is not {} contact)return null;
        if(placingPrint!=null)return contact.Before;
        if(captureHeight==0)return contact.Target;
        return contact.Target with{Y=printPin is {} floor?floor.Y+captureHeight-1:contact.Target.Y+1};
    }
    string PrintHint(Contact? hit){
        if(workingGuide!=null)return GuideHint();
        if(staging && projection!=null)return "RMB save guide · Ctrl + RMB move · Esc cancel";
        if(projection!=null)return $"{projection.Cells.Count} blocks · RMB build · Ctrl + RMB move · Esc cancel";
        var at=PrintPoint(hit);
        if(at!=printHover){
            printHover=at;TerrainView.BrushMarks(printPin,at,null);
        }
        if(placingPrint!=null)return $"{placingPrint.Name} · RMB preview · Esc cancel";
        if(printPin is not {} start || at is not {} end)return captureHeight==0?"Blueprint · RMB first corner · Esc cancel":
            $"Blueprint · {captureHeight} layers · RMB ground corner · Esc cancel";
        return $"Blueprint {Math.Abs(start.X-end.X)+1} × {Math.Abs(start.Y-end.Y)+1} × {Math.Abs(start.Z-end.Z)+1} · RMB opposite corner · Esc cancel";
    }
    void PrintClick(Contact? hit,bool back){
        if(workingGuide!=null){
            if(back)AskForHelp();else FitNext();
            return;
        }
        if(back){
            if(printPin==null && projection==null){StopPrint();return;}
            projection=null;printPin=printHover=null;TerrainView.BrushMarks(null,null,null);return;
        }
        if(projection!=null){
            if(staging && placingPrint is {} staged && printPin is {} origin){
                if(Land.MarkGuide(journey!.Players,Seat,staged,origin,printTurn) is {} error){Notice(error);return;}
                projection=null;Changed();WorkHere();return;
            }
            if(Land.ApplyStroke(projection,journey!.Players,Seat) is {} problem){Notice(problem);return;}
            if(Walker.Creative)previousBrush[Seat]=projection;
            int n=projection.Cells.Count;
            mapKey=null;StopPrint();toolHand.Start();Animate();
            Notice(n+" blocks placed"+(Walker.Creative?" · Undo in Build → Terrain":""));
            return;
        }
        if(hit is not {} target){Notice("Choose a nearby block");return;}
        if(placingPrint is {} print){
            var origin=target.Before;
            if(Land.ProjectPrint(journey!.Players,Seat,print,origin,printTurn,out projection,staging) is {} error){Notice(error);return;}
            if(staging)printPin=origin;
            TerrainView.BrushMarks(origin,origin+print.Size(printTurn)+new Cell(-1,-1,-1),projection,true);
            return;
        }
        var point=PrintPoint(hit)!.Value;
        if(printPin is not {} corner){
            printPin=point;TerrainView.BrushMarks(printPin,null,null);return;
        }
        if(Land.CapturePrint(Walker,corner,point,out draftPrint) is {} issue){Notice(issue);return;}
        originalPrint=draftPrint;StopPrint();OpenPanel(PanelId.Blueprinting);
    }
}
