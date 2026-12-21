using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    // TownNovel's main, social and gesture replies, with the same meeting,
    // apology and on-duty rules in each window. The host resolves the words.
    static string SocialOpening(string first,int look,int hearts,SocialView view){
        var cast=TownBackground.For(look);
        if(!view.Known(hearts))return $"Hi, I’m {first}. "+cast.Greeting;
        if(view.Rapport<0)return "I’m still a little hurt. Could we take it slowly?";
        return view.Rapport>=4?"I was hoping I’d see you today.":cast.Opening;
    }
    static string Question(SocialTopic topic,int hearts)=>topic switch{
        SocialTopic.Meet=>"Nice to meet you.",
        SocialTopic.Roots=>hearts>=4?"What made you stay?":"Are you from here?",
        SocialTopic.Mood=>"How are you feeling?",
        SocialTopic.Skills=>"What have you been practising?",
        SocialTopic.Prefer=>"Which would you prefer?",
        SocialTopic.Outcome=>"How did it go?",
        SocialTopic.SharedOutcome=>"How did that turn out?",
        SocialTopic.Walking=>"How’s it going?",
        SocialTopic.Progress=>"When are you going?",
        SocialTopic.Praise=>"Good to see you.",
        SocialTopic.Criticise=>"That was lousy.",
        SocialTopic.Apologise=>"I’m sorry.",
        SocialTopic.HighFive=>"High five?",
        SocialTopic.Pat=>"A pat on the head?",
        SocialTopic.Shoulders=>"Shoulder rub?",
        SocialTopic.Tickle=>"Are you ticklish?",
        _=>throw new ArgumentOutOfRangeException(nameof(topic))};
    static Response TalkOption(SocialView view,int hearts,Action<SocialRequest> ask,SocialTopic topic)=>
        new(Question(topic,hearts),()=>ask(new(topic,view.Turn)));
    static Response FirstTopic(SocialView view,int hearts,Action<SocialRequest> ask)=>
        TalkOption(view,hearts,ask,!view.Known(hearts)?SocialTopic.Meet:hearts==0?SocialTopic.Roots:SocialTopic.Mood);

    static string GiveSupply(Tile item)=>item switch{
        Tile.FishingHook=>"Give a fishing hook",Tile.Seeds=>"Give a wheat seed",
        Tile.Apple=>"Give an apple",Tile.Berries=>"Give berries",
        _=>"Give one "+Label(item).ToLowerInvariant()};

    static Response? AdviceOption(int look,SocialView view,Action<SocialRequest> ask,Action back,
        Action<string,string,Action,Response[]> show){
        if(view.Advice==AdviceStage.None)return null;
        var fork=StoryFork.For(look);
        Response Pick(string label,SocialTopic topic)=>new(label,()=>ask(new(topic,view.Turn)));
        return view.Advice switch{
            AdviceStage.Question=>new(fork.Subject,()=>show(fork.Question,fork.Subject,back,[
                Pick(fork.Left.Reply,SocialTopic.Left),Pick(fork.Right.Reply,SocialTopic.Right),
                Pick("Which would you prefer?",SocialTopic.Prefer),new("Back",back)])),
            AdviceStage.Planned when view.Offer!=Tile.Air=>new(GiveSupply(view.Offer),
                ()=>ask(new(SocialTopic.Supply,view.Turn,view.Offer)),Item:view.Offer),
            AdviceStage.Planned=>Pick("When are you going?",SocialTopic.Progress),
            AdviceStage.Walking=>Pick("How’s it going?",SocialTopic.Walking),
            AdviceStage.Join=>Pick(fork.Pick(view.Choice).Join,SocialTopic.Join),
            AdviceStage.Shared=>Pick("How did that turn out?",SocialTopic.SharedOutcome),
            _=>Pick("How did it go?",SocialTopic.Outcome)};
    }

    static void SocialReplies(int look,SocialView view,int hearts,SocialRequest request,string words,Action<SocialRequest> ask,
        Action story,Action back,Action<string,string,Action,Response[]> show){
        Response Option(SocialTopic kind)=>TalkOption(view,hearts,ask,kind);
        var fork=StoryFork.For(look);
        string cue="You  /  "+(request.Topic switch{
            SocialTopic.Supply=>GiveSupply(request.Item),
            SocialTopic.Left=>fork.Left.Reply,SocialTopic.Right=>fork.Right.Reply,
            SocialTopic.Join=>fork.Pick(view.Choice).Join,
            _=>Question(request.Topic,hearts)});
        void Gestures(){
            var options=new List<Response>{Option(SocialTopic.HighFive)};
            foreach(var kind in new[]{SocialTopic.Pat,SocialTopic.Shoulders,SocialTopic.Tickle})
                if(view.CanAsk(kind,hearts))options.Add(Option(kind));
            options.Add(new("Back",Main));
            show("A little gesture…","",Main,[..options]);
        }
        void Main(){
            var options=new List<Response>{
                new(hearts>0?"Tell me about yourself.":"How did you get started?",story),
                Option(SocialTopic.Roots)};
            if(AdviceOption(look,view,ask,Main,show) is {} advice)options.Insert(0,advice);
            if(view.Trained)options.Add(Option(SocialTopic.Skills));
            if(hearts>0){
                options.Add(Option(SocialTopic.Mood));
                options.Add(Option(SocialTopic.Praise));
                options.Add(new("A little gesture…",Gestures));
                options.Add(Option(view.Rapport<0?SocialTopic.Apologise:SocialTopic.Criticise));
            }
            options.Add(new("Back",back));
            show(words,cue,back,[..options]);
        }
        Main();
    }
}
