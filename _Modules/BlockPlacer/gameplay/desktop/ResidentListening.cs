namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    // TownQuiet.AtVas and ListenTo at d0a742f779b, paired by speaker rather
    // than save slot. Use the same TownNovel cards from the existing wardrobe.
    internal static (string Pose,string Line,string Ask,string Answer) Confidence(string first)=>first switch{
        "Lucy"=>("rev5","Mum’s writing is fading on the market signs. I’ve been tracing it at night.",
            "What was her favourite sign?","The one for sour plums. She drew a little face with its cheeks sucked in."),
        "Vas"=>("market","Funny how I know how everyone takes their tea except me.",
            "What would you pick?","Something I could drink slowly. Maybe toasted rice tea."),
        "Lee"=>("rev3","Dad wrote to ask how the forge is doing. I’ve started my reply six times.",
            "What do you want him to know?","That I made something I’m proud of. Without him taking the hammer."),
        "Clover"=>("rev2","I keep taking cuttings over to my aunt. I think she’d rather I just stayed a bit.",
            "What do you two talk about?","Usually the people walking past. She knows every dog by name."),
        "Anna"=>("rev5","I keep listening for the clinic bell, even here.",
            "Can the clinic manage tonight?","They’ve got the late shift covered. It’s just hard switching off."),
        "Cherry"=>("rev2","Grandad’s line keeps tangling. He was the one who taught me all my knots.",
            "Does he still take you fishing?","He taps on my window before dawn. Three taps means he’s packed breakfast."),
        "Chesa"=>("rev2","My old dog still brings me her lead, but she can’t quite make it up the hill.",
            "Where does she like to go?","Down to the water. She can smell a wet stick from half a mile away."),
        "Fiona"=>("rev3","The sound of a stall coming down still makes me feel like I ought to pack.",
            "Do you miss travelling?","Sometimes. But I love waking up knowing which way the light comes in."),
        "Justin"=>("rev3","Dad still walks down to count the ropes before my first crossing. I wish he’d sleep in.",
            "How do you know he’s there?","You can hear him whistling all the way from the landing."),
        "Kira"=>("rev5","Every time I fill a pot, part of me still wonders how I’m going to pay for it.",
            "Who fed you when you got here?","Everyone, a little at a time. Even the salt came in somebody’s pocket."),
        "Kora"=>("rev5","My sister hasn’t written back. I’m hoping it’s just planting season.",
            "What’s she growing this year?","Beans if she’s taken my advice. More potatoes if she hasn’t."),
        "Laura"=>("rev5","I’ve redrawn that flood line so many times I see it when I close my eyes.",
            "What do you see on the map?","Every house we got dry. And how close we came to losing them."),
        "Lex"=>("rev3","A new hand at the mill asked where I slept when I first got here. Took me right back.",
            "What did you tell them?","The truth. Even the part about sleeping on a pile of sawdust."),
        "Luna"=>("turn","It’s strange seeing the ferry from below. Sometimes I forget how busy it gets up here.",
            "What can you hear down there?","The chains and the engine. All that shouting disappears."),
        "Ren"=>("rev3","There’s a watch on my bench I keep putting off. The spring’s thinner than a hair.",
            "Who brought the watch in?","Lex. He says there’s no hurry. I know what that watch means to him."),
        "Sophie"=>("rev4","I’ve been making lanterns for everyone else. I haven’t kept one for myself in years.",
            "Which one would you keep?","A blue one. Something small for the window."),
        _=>throw new ArgumentOutOfRangeException(nameof(first))
    };

    static void ListenTo(string first,Action back,Action<string,string,Response[]> present){
        var talk=Confidence(first);
        void Answer()=>present(talk.Answer,"You  /  "+talk.Ask,[new("Continue",back)]);
        present(talk.Line,"",[new(talk.Ask,Answer),new("Stay a little longer.",back)]);
    }
}
