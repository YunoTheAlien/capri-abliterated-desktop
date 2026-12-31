using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using BlockPlacer.Gameplay;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal ExplorerState Partner=>journey!.Players[1];
    internal static readonly string CompanionName=LaunchName();
    static string LaunchName(){
        string value=Environment.GetEnvironmentVariable("BLOCKPLACER_COMPANION_NAME")??"";
        string name=string.Concat(value.Where(c=>!char.IsControl(c))).Trim();
        return name.Length==0?"Neon":name[..Math.Min(48,name.Length)];
    }
    Observer? company;
    LandView? companyView;
    ToolSwing? companyTool;
    GardenHelp? gardenHelp;
    static string GardenHint(Key key,GardenProgress? progress,int water){
        string shortcut=(key==Key.LeftCtrl?"Ctrl":key.ToString())+" + RMB";
        return progress is {} job?
            $"{CompanionName}   ·   Watered {job.Watered}/{job.Total}   ·   {water} left   ·   {shortcut} cancel":
            $"{shortcut}   Ask {CompanionName} to water 3×3   ·   {water} left";
    }
    void CancelOutdoorTasks(){
        CancelTreeHelp();
        CancelGarden();
    }
    void CancelGarden(){
        if(gardenHelp==null)return;
        Partner.ResetPath();gardenHelp=null;
    }
    void AskGarden(){
        if(gardenHelp!=null){CancelGarden();Notice("Watering cancelled");}
        else if(TreeHelpActive)Notice("Finish chopping first");
        else if(assignment!=null)Notice("Finish construction first");
        else if(Walker.PlacementTarget(Land) is not {} hit)Notice("Aim at a growing crop");
        else if(GardenHelp.Request(Land,journey!.Players,hit.Target,out gardenHelp) is {} problem)Notice(problem);
        else if(notice.Text=="Watering cancelled" || notice.Text.StartsWith("Watered ")){
            noticeUntil=0;notice.Text="";noticePanel.Visibility=Visibility.Collapsed;
        }
        OutdoorAim();
    }
    bool AdvanceGarden(int ms){
        if(gardenHelp is not {} job)return false;
        var before=job.Progress;
        bool done=job.Advance(Land,journey!.Players,ms,out var note);
        if(job.Progress.Watered!=before.Watered)Changed();
        if(done){CancelGarden();Notice(note!);}
        return true;
    }
    void ClearCompany(){
        CancelOutdoorTasks();
        if(company!=null)companyView!.View.Children.Remove(company.Root);
        company=null;companyView=null;
    }
    static Observer CompanionModel(string? directory,bool neon,ToolSwing swing){
        string name=neon?"Neon":"Explorer";
        var wear=WearSettings.Read(directory==null?null:LoadLocal<WearSettings>(directory,name+".parts.json"));
        var off=directory==null?null:LoadLocal<string[]>(directory,name+".look.json");
        var hiddenParts=Explorer.Outfit.Where(p=>off==null?!p.Default:off.Contains(p.Id))
            .Select(p=>p.Id).Concat(wear.Muted).ToHashSet();
        return new Observer(ExplorerModel.Make(wear.Parts(hiddenParts)),wear,hiddenParts,swing);
    }
    internal void UpdateCompany(int ms){
        if(!TreePlay() || TreeHelpActive)aimOffer.Clear();
        if(treeLand!=null && treeLand!=journey?.Land)ClearTreeHelpResult();
        if(TreeHelpActive && !TreePlay())CancelTreeHelp();
        if(treeWork is {Stalled:true} && (!TreePlay() || Environment.TickCount64>=exampleUntil))ClearTreeHelpResult();
        if(previousTree!=null && (!Partner.Joined || !previousTree.BelongsTo(journey!)))previousTree=null;
        if(gardenHelp!=null && (NeonSeat || !Partner.Joined || Partner.WaitHere || Walker.Held()!=Tile.WateringCan))CancelGarden();
        if(guideChanged){RefreshGuide();OutdoorAim();}
        if(assignment!=null && (NeonSeat || !Partner.Joined || Partner.WaitHere)){
            CancelHelp();
            if(printActor==Walker){RefreshGuide();OutdoorAim();}
        }
        if(companyView!=TerrainView || NeonSeat || !Partner.Joined){
            if(company!=null)ClearCompany();
            if(NeonSeat || !Partner.Joined)return;
        }
        var friend=Partner;
        if(ms>0){
            var before=friend.Feet;
            if(!AdvanceHelp(ms) && !AdvanceGarden(ms) && !AdvanceTreeHelp(ms))friend.FollowExplorer(Land,Walker,ms*.001f);
            if(before!=friend.Feet)SaveLater(clock.ElapsedMilliseconds);
        }
        if(Vector3.DistanceSquared(Walker.Feet,friend.Feet)>32*32){
            if(company!=null)ClearCompany();
            return;
        }
        companyTool??=new();
        if(company==null){
            company=CompanionModel(saveDirectory,true,companyTool);
            companyView=TerrainView;
            companyView.View.Children.Add(company.Root);
        }
        var held=assignment!=null?Tile.BuilderHammer:gardenHelp!=null?Tile.WateringCan:friend.Held();
        var stats=FirstTool(friend,held);
        companyTool.Equip(held,stats?.Head??Tile.Air,stats?.Hilt??default);
        bool chopping=treeWork is {Swinging:true};
        if(chopping && !companyTool.Active)companyTool.Start();
        companyTool.Tick(ms,chopping);
        company.Update(friend,companyTool,ms,[],false,assignment==null && gardenHelp==null?HeldLoad(friend,1):default,
            gardenHelp?.Progress);
    }
    internal bool AimAtCompanion(float reach)=>!NeonSeat && company!=null && Walker.FacingCompanion(Partner,reach);

    void CompanionPage(DockPanel page){
        var body=new StackPanel();page.Children.Add(body);
        body.Children.Add(SectionBand("COMPANION"));
        var row=TableLine(0,78);
        string label="Ask "+CompanionName+" to join you";
        var title=Text(label,15,bright,true);title.TextWrapping=TextWrapping.Wrap;
        At(row,0,title);
        string message;
        var status=Text("",14,muted);status.TextWrapping=TextWrapping.Wrap;
        void Invite(){
            if(!Partner.JoinBeside(Land,Walker)){
                status.Text="Find a clear spot beside you with solid ground and room to stand.";
                return;
            }
            ClearCompany();Changed();DrawSettings();
        }
        var toggle=OptionButton(Partner.Joined?"On":"Off",()=>{
            if(!Partner.Joined){Invite();return;}
            Partner.Joined=Partner.WaitHere=false;ClearCompany();Changed();DrawSettings();
        },Partner.Joined);
        AutomationProperties.SetName(toggle,label);toggle.IsEnabled=!NeonSeat;
        At(row,1,toggle);body.Children.Add(row);
        if(NeonSeat)message="Switch to You on Home to invite your companion.";
        else if(!Partner.Joined)message="Bring your Neon explorer beside you in this world. Both packs stay separate.";
        else{
            var line=Line();
            line.Children.Add(VillageButton(Partner.WaitHere?"Follow me":"Wait here",()=>{
                CancelOutdoorTasks();Partner.WaitHere=!Partner.WaitHere;Changed();DrawSettings();
            }));
            line.Children.Add(VillageButton("Call beside me",Invite));
            body.Children.Add(line);
            message=(Partner.WaitHere?"Waiting. ":"Following. ")+
                $"Aim at {CompanionName} and press {keys["talk"]} to switch between following and waiting. Call again if the path is blocked.";
        }
        status.Text=message+(!NeonSeat && Partner.Joined?CareHint(Partner.Survival.Wounds):"");body.Children.Add(status);
    }
}
