using System.Windows.Controls;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal sealed partial class SharedWindow
    {
        RecruitPreview? applicant;
        int offeredRole;
        double candidateOffset;
        void RecruitmentPanel(StackPanel body,RosterPage page,RosterQuery query,RecruitPreview offer){
            var columns=TableLine(249,284,0);columns.Height=394;body.Children.Add(columns);
            var left=new DockPanel();var centre=new StackPanel();var right=new StackPanel();
            At(columns,0,WornPanel(left));At(columns,1,WornPanel(centre));At(columns,2,WornPanel(right));
            var selectedPost=page.Vacancies.FirstOrDefault(p=>p.Front==vacancy);
            void Preview(int look){
                if(page.Vacancies.Length==0)return;
                RequestRoster(query with{Action=RosterAction.Recruit,Target=selectedPost?.Front??page.Vacancies[0].Front,Value=look});
            }
            Docked(left,SectionBand("RECRUIT","Neoni Town"));
            Docked(left,VillageButton("Random recruit",()=>Preview(-1),offer.Look>=Tenant.Generated,Glyph("Residents")),Dock.Bottom);
            var choices=new StackPanel();var list=VillageRows(choices,candidateOffset);left.Children.Add(list);
            list.ScrollChanged+=(_,_)=>{if(list.IsDescendantOf(shade))candidateOffset=list.VerticalOffset;};
            for(int i=0;i<Valley.TownNames.Length;i++){
                int look=i;
                bool taken=offer.Unavailable(i);
                var row=ChoiceRow(TownPicture(i,43,0),Valley.TownNames[i],taken?"Unavailable":"Available",
                    offer.Look==i,()=>Preview(look));
                if(taken){
                    row.IsEnabled=false;row.Opacity=.6;
                    System.Windows.Automation.AutomationProperties.SetName(row,Valley.TownNames[i]+", unavailable");
                }
                choices.Children.Add(row);
            }
            centre.Children.Add(SectionBand(offer.Name.ToUpperInvariant()));
            if(jobs)centre.Children.Add(RoleMenu(offeredRole,job=>{offeredRole=job;jobs=false;ShowDirectory();}));
            else centre.Children.Add(ResidentPortrait(offer.Model(offeredRole),direction,d=>direction=d));
            centre.Children.Add(VillageButton(VillagePlan.Roles[offeredRole]+"   ▾",()=>{jobs=!jobs;ShowDirectory();}));
            var hire=VillageButton("Hire",()=>RequestRoster(query with{Action=RosterAction.Hire,Who=offer.Id,
                Target=vacancy,Job=offeredRole,Search="",Page=0}),true);
            hire.IsEnabled=selectedPost!=null && !jobs;centre.Children.Add(hire);
            right.Children.Add(SectionBand("WORKPLACE",page.Town!.Name));
            var places=new StackPanel();
            foreach(var option in page.Vacancies){
                places.Children.Add(ChoiceRow(ItemArt(VillagePlan.Beam(option.Style),30),VillagePlan.Names[option.Design],
                    $"{option.Front.X}, {option.Front.Z}",option.Front==vacancy,()=>{
                        vacancy=option.Front;offeredRole=VillagePlan.Suggested(option.Design);jobs=false;ShowDirectory();
                    },compact:true));
            }
            if(places.Children.Count==0)places.Children.Add(Text("No open jobs",14,muted));
            var scroll=VillageRows(places);scroll.Height=260;right.Children.Add(scroll);
            if(page.BuildingPages>1)right.Children.Add(Pager(page.BuildingPage,page.BuildingPages,n=>{
                jobs=false;vacancy=null;RequestRoster(query with{BuildingPage=n});
            }));
            right.Children.Add(Compact(selectedPost==null?"Choose a workplace":"Suggested role",13,muted));
            if(selectedPost!=null)right.Children.Add(Compact(VillagePlan.Roles[VillagePlan.Suggested(selectedPost.Design)],15,gold,true));
        }
    }
}
