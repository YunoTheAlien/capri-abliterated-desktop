using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    static string DailyLine(int look,DailyAnswer answer)=>LaneTopics.For(look).Questions[answer.Topic].Answer(answer.Reply);
    static string DailyCue(int look,DailyAnswer answer)=>"You  /  "+LaneTopics.For(look).Questions[answer.Topic].Choice(answer.Reply);
    // DiveTown.Jobs is indexed in Town save order. Use the speaker's name
    // because Riverside uses an alphabetical portrait index.
    static string TownRole(string name)=>name switch{
        "Lucy"=>"Shopkeeper","Vas"=>"Innkeeper","Lee"=>"Blacksmith","Clover"=>"Farmer","Anna"=>"Nurse",
        "Cherry"=>"Fisher","Chesa"=>"Vet","Fiona"=>"Waitress","Justin"=>"Ferry captain","Kira"=>"Bartender",
        "Kora"=>"Farmhand","Laura"=>"Mayor","Lex"=>"Carpenter","Luna"=>"Diver","Ren"=>"Clockmaker","Sophie"=>"Lantern maker",
        _=>throw new ArgumentOutOfRangeException(nameof(name))
    };

    // The question and its saved reply occupy the same scene in both windows.
    // The host still owns the daily quote, the activity and all payments.
    static void TownChat(int look,DailyQuestion? question,DailyAnswer? last,LaneGreeting greeting,
        Action close,Action? give,Action<DailyQuestion,int> answer,Response? invitation,
        Action<string,string,int,SocialKeys,Response[]> show){
        var topics=LaneTopics.For(look);
        if(question!=null){
            var prompt=topics.Questions[question.Topic];
            show(prompt.Question,topics.Greeting(greeting,last),-1,new(give,Daily:true),
                [new(prompt.First,()=>answer(question,0)),new(prompt.Second,()=>answer(question,1))]);
        }else if(last!=null){
            show(DailyLine(look,last),DailyCue(look,last),last.Reply,new(give,Offer:invitation,Daily:true),
                [new("Back",close)]);
        }
    }
}
