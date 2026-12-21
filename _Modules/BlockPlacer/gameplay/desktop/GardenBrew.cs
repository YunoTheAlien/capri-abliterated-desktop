using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    static void GardenBrew(BrewOffer tea,Action back,Action check,Action<BrewOffer> serve,
        Action<string,string,Response[]> show){
        string line,caption,button;
        if(tea.Empty){
            caption="Garden brew   ·   One berry for three cups";
            line=tea.HasFruit?"I'll crush a berry and let it steep. Shall I put a pot on for everyone?":
                "Bring me a berry for the pot. I can also use spare herbs from the village cart on my shift.";
            button="Brew with one berry";
        }else{
            int n=tea.Pot!.Cups;
            caption="Garden brew   ·   "+(n==1?"One cup left":n+" cups left");
            line=tea.Seconds>0?$"Give it another {tea.Seconds} {(tea.Seconds==1?"second":"seconds")}. The colour deepens as it steeps.":
                tea.Wounds==0?"You're in good health. I'll save the tea for someone who needs it.":
                "It's just cool enough to drink. A cup restores up to three health.";
            button="Drink a cup";
        }
        show(line,caption,[tea.CanServe?new(button,()=>serve(tea)):new("Check the pot",check),new("Back to work",back)]);
    }

    static string BrewReply(BrewOffer order)=>order.Empty?
        "I've put the kettle on. Give it thirteen seconds, then come back for a cup.":
        order.Pot!.Cups==1?"That's the last cup. I'll rinse the pot for next time.":
        order.Pot.Cups==2?"Here you go. I'll keep the last cup warm.":
        "Drink it while it's warm. There's enough left to share.";
    static string BrewReceipt(BrewOffer order)=>order.Empty?"One berry used   ·   Three cups steeping":
        $"+{Math.Min(order.Wounds,3)} health   ·   "+(order.Pot!.Cups switch{
            1=>"Pot empty",2=>"One cup left",_=>"Two cups left"
        });
}
