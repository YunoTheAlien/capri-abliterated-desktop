using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal sealed partial class SharedWindow
    {
        static string CompanyStatus(PlayView state)=>state.Other!=null?"2 players":
            state.Companion is {} friend?CompanionName+(friend.Garden!=null?" watering":friend.Waiting?" waiting":" following"):"Waiting for player";
        bool AskCompany(){
            if(Snapshot?.Companion is not {InReach:true} friend)return false;
            Queue(new(PlayAction.Company,Order:friend.Waiting?CompanyOrder.AskFollow:CompanyOrder.AskWait));
            return true;
        }
        void CompanyButtons(StackPanel body,CompanionView? friend){
            void Order(CompanyOrder order){
                stopPending=false;
                Queue(new(PlayAction.Company,Order:order));
            }
            if(friend==null){
                body.Children.Add(VillageButton("Invite "+CompanionName,()=>Order(CompanyOrder.Invite)));
                return;
            }
            var row=new UniformGrid{Rows=1};
            row.Children.Add(VillageButton(friend.Waiting?"Follow me":"Wait here",
                ()=>Order(friend.Waiting?CompanyOrder.Follow:CompanyOrder.Wait)));
            row.Children.Add(VillageButton("Call beside me",()=>Order(CompanyOrder.Call)));
            row.Children.Add(VillageButton("Leave party",()=>Order(CompanyOrder.Leave)));
            body.Children.Add(row);
        }
    }
}
