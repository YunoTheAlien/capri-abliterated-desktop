namespace BlockPlacer.Gameplay;

public enum LaneGreeting { Everyday,Festival,Rain,Break }
public sealed record DailyAnswer(long Day,int Topic,int Reply);
public sealed record DailyQuestion(long Day,int Seat,int Topic)
{
    // DiveChats starts the five shopkeepers with a short serial, then
    // cycles three questions. Each visitor alternates two questions.
    static bool Shop(int look)=>Valley.TownNames[look%16] is "Lucy" or "Vas" or "Lee" or "Clover" or "Anna";
    internal static bool Valid(Tenant t)=>t.DailyChats==null ||
        t.Named && t.DailyChats.Length==2 && t.DailyChats.All(a=>a==null ||
            a.Day>=0 && a.Reply is 0 or 1 && a.Topic>=0 && a.Topic<(Shop(t.Look)?8:2));
    public static DailyQuestion? Next(int look,int seat,long day,DailyAnswer? last){
        if(last==null)return new(day,seat,0);
        if(last.Day>=day)return null;
        return new(day,seat,Shop(look)?last.Topic==7?5:last.Topic+1:1-last.Topic);
    }
}

public sealed partial class Valley
{
    public LaneGreeting GreetingAt(VillageLot? lot,Tenant person,ExplorerState player){
        if((lot??HomeOf(null,person)) is {} address && Visiting(address,person) is {} visit)
            return visit.Lantern?LaneGreeting.Festival:LaneGreeting.Break;
        if(lot!=null && person.Job==5 && EventAt(lot) is {Pattern:>0})return LaneGreeting.Festival;
        return RainReaches(Cell.At(player.Eye()))?LaneGreeting.Rain:LaneGreeting.Everyday;
    }

    public bool AnswerDaily(VillageLot? lot,Tenant person,int seat,DailyQuestion question,int reply){
        if(question==null || reply is not (0 or 1) || !CanTalk(lot,person,seat) ||
            question!=DailyQuestion.Next(person.Look,seat,MarketDay,person.DailyChats?[seat]))return false;
        // A daily question can also be the first ordinary conversation.
        // Reading after a chat or date never bypasses its wait or adds a second reward.
        if(person.ChatDay[seat]!=MarketDay && person.NextVisit[seat]==0)
            RecordVisit(person,seat,TownReply.Daily);
        person.DailyChats??=new DailyAnswer?[2];
        person.DailyChats[seat]=new(MarketDay,question.Topic,reply);
        return true;
    }
}
