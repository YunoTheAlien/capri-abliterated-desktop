using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    delegate void HousingScene(string place,string line,Action back,Action? more,bool menu,string cue,params Response[] rows);
    static string ArrivalLine(int design)=>
        $"I brought the plans for my {VillagePlan.Names[design].ToLowerInvariant()}. Pick a spot for my letterbox and I'll do the building once the timber and stone arrive.";

    // The local and connected games share the same dialogue and choices.
    // The caller handles the actual transfers against the current expedition.
    static void Housing(HomeReport home,bool employed,HousingScene show,Action social,Action chat,
        Response plans,Action take,Action<PackCount> help){
        var place=VillagePlan.Names[home.Design];
        string centre=$"{home.Town} · Centre {home.At.X}, {home.At.Z}";
        switch(home.Stage){
            case HomeStage.Request:
                string shift=employed?"I'd love a place of my own near work.":"I'd like a place of my own here.";
                show(place,shift+" Pick a spot for my letterbox and I'll build the house when the timber and stone arrive.",
                    social,chat,false,centre,new("Take home plan",take),new("Later",social));
                return;
            case HomeStage.Carried:
                show(home.Town,"You've got my letterbox. Shall we find a spot for it near the village?",
                    social,chat,false,centre,new("Select letterbox",take),new("Later",social));
                return;
            case HomeStage.Stored:
                show(home.Town,"My letterbox is packed. Bring it back here so we can pick a spot for the house.",
                    social,chat,false,centre,new Response("Back",social));
                return;
        }
        string line=home.Stage switch{
            HomeStage.Supplies when home.Timber!=null || home.Stone!=null=>
                "I can take a few supplies for my house now. You can also drop them at the letterbox.",
            HomeStage.Supplies=>"I'm waiting on supplies. You can leave them at the letterbox, or a village builder can bring them.",
            HomeStage.Building=>"I'm still moving. Come by once the sign is up.",
            HomeStage.Sheltering=>"I'm waiting until it's safe to work on the house.",
            HomeStage.Finished=>"The last of the work is done. Come round for tea sometime.",
            HomeStage.Settled=>"I'm leaving the house as it is for now.",
            HomeStage.AwaitingHall=>$"We need a level {home.Level+1} hall first.",
            HomeStage.Ready=>"I've got the materials. I'll work on the house over the coming days.",
            HomeStage.Closed=>"I still need supplies, but deliveries are closed.",
            _=>"I'm working on my house. Could you spare some supplies?"
        };
        string hint=$"Level {home.Level}   ·   {home.At.X}, {home.At.Z}"+
            (home.Wood+home.Rock>0?$"   ·   Still needed   {home.Wood} wood   {home.Rock} stone":"");
        if(home.Stage is not (HomeStage.Improving or HomeStage.Supplies)){
            show(place,line,social,chat,false,hint,plans,new("Back",social));return;
        }
        Response Offer(PackCount? offer,int needed,string material){
            if(offer==null)return new(needed>0?$"Need {needed} {material}":"No "+material+" needed",null);
            return new($"Bring {offer.Count} × {Label(offer.Item)}",()=>help(offer));
        }
        show(place,line,social,chat,true,hint,Offer(home.Timber,home.Wood,"wood"),Offer(home.Stone,home.Rock,"stone"),plans,new("Back",social));
    }
}
