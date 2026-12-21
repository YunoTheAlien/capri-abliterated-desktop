using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    static string SpecialLabel(TownSpecial offer)=>offer.Kind==SpecialKind.Lunch?"Packed lunch":"Companion care";
    static string SpecialLine(TownSpecial offer)=>offer.Kind switch{
        SpecialKind.Lunch when offer.Meals==0=>"I've packed the last lunch. Sell potatoes to Vas or send some from the farm.",
        SpecialKind.Lunch when offer.Full=>"Your pack's full. Make room for one loaf and come back.",
        SpecialKind.Care when offer.Wounds<0=>$"Bring {CompanionName} close so I can check for injuries.",
        SpecialKind.Care when offer.Wounds==0=>$"{CompanionName} looks healthy. Save your coins.",
        _ when offer.Coins<TownSpecial.Price=>"You'll need two festival coins. Try selling spare crops at the market.",
        SpecialKind.Care=>$"Let me patch up {CompanionName}. I can restore up to four health.",
        SpecialKind.Lunch when offer.Meals==1=>"There's one lunch left on the cart. Shall I wrap it for you?",
        _=>"There's fresh bread on the cart. Want me to wrap a loaf for the road?"
    };
    static void ShowSpecial(TownSpecial offer,Action back,Action refresh,Action<TownSpecial> confirm,
        Action<string,string,Response[]> show){
        string cue=$"{SpecialLabel(offer)}   ·   You have {offer.Coins} festival coins";
        var first=offer.Ready?new Response($"Pay {TownSpecial.Price} coins",()=>confirm(offer)):
            new Response("Check again",refresh);
        show(SpecialLine(offer),cue,[first,new("Back to work",back)]);
    }
    static string SpecialReply(TownSpecial paid)=>paid.Kind==SpecialKind.Lunch?
        "There. I put the crust on top so it won't get squashed.":"All patched up. Take it easy on the way home.";
    static string SpecialReceipt(TownSpecial paid){
        string result=paid.Kind==SpecialKind.Lunch?"One loaf packed":$"{CompanionName}   +{Math.Min(paid.Wounds,4)} health";
        return $"{result}   ·   {paid.Coins-TownSpecial.Price} coins left";
    }
    static string CareHint(int wounds)=>wounds==0?"":$" {wounds} health missing. Visit Chesa for care.";
}
