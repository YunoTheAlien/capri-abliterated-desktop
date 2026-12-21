namespace BlockPlacer.Gameplay;

public enum SocialTopic { Meet,Roots,Mood,Praise,Criticise,Apologise,HighFive,Pat,Shoulders,Tickle,Skills,
    Left,Right,Prefer,Progress,Join,Outcome,Supply,SharedOutcome,Walking }
public sealed record SocialRequest(SocialTopic Topic,int Turn,Tile Item=Tile.Air);
public sealed record SocialView(int Turn,int Rapport,bool OnDuty,int Stress=0,bool Trained=false,
    AdviceStage Advice=AdviceStage.None,int Choice=-1,Tile Offer=Tile.Air){
    public bool Valid()=>Turn>=0 && Rapport is >=-12 and <=12 && Stress is >=0 and <=6 && Enum.IsDefined(Advice) &&
        (Offer==Tile.Air || Advice==AdviceStage.Planned && Offer is Tile.FishingHook or Tile.Bark or Tile.Bone or Tile.Seeds or Tile.Apple or Tile.Berries) &&
        (Advice is AdviceStage.None or AdviceStage.Question?Choice==-1:Choice is 0 or 1);
    public bool Known(int hearts)=>Turn>0 || hearts>0;
    public bool CanAsk(SocialTopic topic,int hearts)=>topic switch{
        SocialTopic.Meet=>!Known(hearts),
        SocialTopic.Roots=>Known(hearts),
        SocialTopic.Skills=>Trained && Known(hearts),
        SocialTopic.Left or SocialTopic.Right or SocialTopic.Prefer=>Advice==AdviceStage.Question,
        SocialTopic.Supply=>Advice==AdviceStage.Planned && Offer!=Tile.Air,
        SocialTopic.Progress=>Advice==AdviceStage.Planned,
        SocialTopic.Walking=>Advice==AdviceStage.Walking,
        SocialTopic.Join=>Advice==AdviceStage.Join,
        SocialTopic.Outcome=>Advice==AdviceStage.Result,
        SocialTopic.SharedOutcome=>Advice==AdviceStage.Shared,
        SocialTopic.Pat or SocialTopic.Shoulders or SocialTopic.Tickle=>hearts>=4 && Rapport>=0 && Stress<4 && !OnDuty,
        SocialTopic.Apologise=>hearts>0 && Rapport<0,
        SocialTopic.Criticise=>hearts>0 && Rapport>=0,
        SocialTopic.HighFive or SocialTopic.Mood or SocialTopic.Praise=>hearts>0,
        _=>false};
}

// TownSocial.Respond and TownVoices.Chat. Store a cursor per subject, never
// a transcript. Old saves have no entry until someone chooses a social reply.
public sealed record SocialMemory(int Turn,int Rapport,long LastGesture,byte[] Cues,long Day,PersonalStory? Personal=null){
    internal bool Valid()=>Turn>0 && Rapport is >=-12 and <=12 && LastGesture>=-1 && Day>=0 &&
        Cues is {Length:21} && Cues.All(v=>v<=5) && (Personal==null || Personal.Valid(Day));
}

// TownFavours introductions, TownMemories origins and TownLife interests
// from Timber Road. Key by speaker since Riverside orders the cast differently.
public sealed record TownBackground(int Voice,int Interests,string Greeting,string Opening,string Roots,string Confidence){
    static readonly TownBackground[] Cast=Valley.TownNames.Select(Create).ToArray();
    public static TownBackground For(int look)=>Cast[look%16];
    static TownBackground Create(string name)=>name switch{
        "Lucy"=>new(0,5,"I sell fruit and vegetables at the market. Have you found the farm yet?",
            "Do you usually buy just what you came for? I never manage it.",
            "I grew up behind the market. Mum used to pay me a plum a day to write the labels.",
            "My brother wanted to sell up when Mum retired. We hardly spoke for a year. He brings the first plums in himself now."),
        "Vas"=>new(1,3,"I run the tea house. You’re welcome to stop in for a cup.",
            "How do you take your tea? I ought to ask before I pour.",
            "I was travelling upriver when the ferry stopped for repairs. I helped out at the tea house for a week. That was nine years ago.",
            "I used to leave a town as soon as anyone got to know me. One morning someone saved me a seat. I stayed."),
        "Lee"=>new(2,13,"I’m the smith here. If you hear hammering, that’s probably me.",
            "Have you been up to the quarry yet? Follow the tram rails.",
            "I came for a season at the forge. The old smith left me the keys and went fishing.",
            "I was learning my dad’s trade, but every time I picked up a hammer he took it out of my hands. Here I got to make my own mistakes."),
        "Clover"=>new(3,7,"I look after the gardens. You’ll usually find me with soil on my sleeves.",
            "What grows where you’re from? I’m always looking for something new.",
            "My aunt sent me a cutting from her garden here. When I visited, the whole path smelled of mint.",
            "I needed somewhere quiet after my partner and I split up. My aunt gave me a patch of ground and never asked when I’d be leaving."),
        "Anna"=>new(4,5,"I’m the nurse at the clinic. Have you found your way around yet?",
            "Are you finding your way around all right?",
            "The clinic needed a nurse for one winter. By spring I knew everyone’s name.",
            "When my dad got sick I spent years looking after him. I came here to learn what a day off feels like again."),
        "Cherry"=>new(5,6,"I fish off the jetty most mornings. Do you fish?",
            "Ever tried fishing just after rain? That’s when I have the most luck.",
            "Born here. My grandad taught me to fish off the north pier before I could tie my shoes.",
            "I did try a big fishing boat once. Three weeks at sea and all I could think about was having breakfast on that pier with him."),
        "Chesa"=>new(6,5,"I look after the animals at the clinic. Do you keep hens?",
            "Do you keep any animals? I like knowing their names first.",
            "I brought an injured dog over on the ferry. The clinic had a spare room, so we stayed until she could walk.",
            "My family thought working with animals was a phase. Last month they sent the old dog a blanket. It’s a start."),
        "Fiona"=>new(7,13,"I work at the café. Have you tried the lunch there?",
            "Are you more of a window seat or a corner table person?",
            "I used to work the festival circuit. One rainy night the café let us bring our whole stall inside.",
            "Someone kept following me from town to town. The café owner made sure nobody gave out my shifts. I finally felt safe enough to stay."),
        "Justin"=>new(8,10,"I run the ferry out to the beach. Have we crossed paths on the boat?",
            "Have you been across the river by boat yet?",
            "I was born just up the river. I took over the ferry run from my father.",
            "We argued about that route for years. He wanted me to go to sea; I wanted to be home for supper. These days we eat together."),
        "Kira"=>new(9,3,"I cook here in town. I’ve been trying out a few recipes with orchard fruit.",
            "Is there a dish you miss from home?",
            "I came here to learn what grows along the river. I traded recipes for a few nights above the kitchen.",
            "My last restaurant closed owing money. The first time I filled a pot here, every ingredient came from a different neighbour."),
        "Kora"=>new(10,7,"I sell seeds. Are you planting anything this season?",
            "Got space for a pot on your windowsill?",
            "I followed a rumour about a potato that survives frost. It was true. I opened the seed shop the next spring.",
            "My sister kept our farm when we divided things up. I still send her half of every new seed I find."),
        "Laura"=>new(11,5,"I’m the mayor. Welcome to town!",
            "If you could change one thing about town, what would it be?",
            "I came to help survey the river after a flood. By the time the bridges reopened I’d put down roots.",
            "The first time I ran for mayor I lost by one vote. I’d voted for the other candidate. She taught me most of what I know."),
        "Lex"=>new(12,12,"I work with cedar down at the joinery. That’s why I smell like sawdust.",
            "Have you seen the old trees out past the mill?",
            "I trained at the cedar mill. My first proper job was replacing boards on the middle bridge.",
            "I left home with one saw and a bag of clothes. The mill crew took turns giving me a place to sleep until the joinery opened."),
        "Luna"=>new(13,14,"I dive off the coast. Have you been down to the pier yet?",
            "How deep have you ever been underwater?",
            "I came to dive the channel by the ferry. You can see the old riverbed through the water on a clear day.",
            "After the divorce I wanted one place that didn’t belong to both of us. That stretch of water is mine."),
        "Ren"=>new(14,11,"I repair clocks. I’m still trying to get all the ones in the shop to agree.",
            "Do you wear a watch or go by the sun?",
            "I came to fix the town hall clock. People kept turning up with broken watches, so I rented a bench.",
            "My hands shook after I left the city workshop. Lex sat with me sorting screws for weeks until I could fit springs again."),
        "Sophie"=>new(15,13,"I make paper lanterns for the festivals. Are you new in town?",
            "Do you still write letters? I like getting something I can keep.",
            "I came for the Order of the Returning Light. They meet in the square every lantern festival.",
            "Honestly, I thought I was joining a cult. It was four neighbours with a paper shortage and very strong opinions about glue. I found my people."),
        _=>throw new ArgumentOutOfRangeException(nameof(name))};
    internal string Hobbies(Guid identity){
        int voice=BitConverter.ToInt32(identity.ToByteArray());
        string[] names=["tea","fishing","foraging","minerals"];
        return string.Join(" and ",names.Select((name,i)=>(name,i)).Where(x=>(Interests&(1<<x.i))!=0)
            .OrderByDescending(x=>(voice>>(x.i*7))&127).Select(x=>x.name));
    }
}

public sealed partial class Valley
{
    public SocialView SocialStatus(VillageLot? lot,Tenant person,int seat,ExplorerState? player=null){
        var memory=person.Social?[seat];
        bool working=lot!=null && person.Call==null && Visiting(lot,person)==null;
        int rapport=memory?.Rapport??0;
        if(memory!=null)rapport-=Math.Sign(rapport)*(int)Math.Clamp(MarketDay-memory.Day,0,Math.Abs(rapport));
        int stress=person.Practice?.StressAt(MarketDay)??0;
        var stage=AdviceAt(lot,person,seat,rapport,stress);
        Tile offer=Tile.Air;
        if(stage==AdviceStage.Planned && player!=null){
            StoryIssue(lot,person,StoryFork.For(person.Look).Pick(memory!.Personal!.Choice),out var need);
            if(CanHandOver(person,player,need))offer=need;
        }
        return new(memory?.Turn??0,rapport,working,stress,person.Practice?.Experience.Any(x=>x>0)==true,
            stage,stage is AdviceStage.None or AdviceStage.Question?-1:memory!.Personal!.Choice,offer);
    }

    public string? RespondSocial(VillageLot? lot,Tenant person,int seat,SocialRequest request,ExplorerState? player=null){
        if(!CanTalk(lot,person,seat))return null;
        var view=SocialStatus(lot,person,seat,player);
        int hearts=person.Hearts[seat];
        var topic=request.Topic;
        if(request.Turn!=view.Turn || !view.CanAsk(topic,hearts))return null;
        if(request.Item!=(topic==SocialTopic.Supply?view.Offer:Tile.Air))return null;
        if(topic==SocialTopic.Supply)HandOver(person,player!,view.Offer);
        if(topic==SocialTopic.Join){
            if(SocialVenue(lot,person) is not {} home ||
                !SettleStory(home,person,StoryFork.For(person.Look).Pick(view.Choice)))return null;
            person.Call!.Evening!.Returning=true;
        }
        var role=TownBackground.For(person.Look);
        var previous=person.Social?[seat];
        var personal=previous?.Personal;
        int rapport=view.Rapport;
        long last=previous?.LastGesture??-1;
        byte[] cursors=previous==null?new byte[21]:[..previous.Cues];
        string Chat(int key,params string[] lines){
            int index=(cursors[key]==0?role.Voice:cursors[key]-1)%lines.Length;
            cursors[key]=(byte)(1+(index+1)%lines.Length);
            return lines[index];
        }
        string Feeling(){
            if(rapport< -3)return Chat(0,"I’m still a little hurt. Could we take it slowly?",
                "I’m not quite over what happened.",
                "Can we give it a little time? I’m still upset.",
                "I want to talk, just not about that yet.");
            if(view.Stress>=4)return Chat(1,"I’m worn out. A quiet minute with you would be nice.",
                "I could fall asleep sitting up today.",
                "I need somewhere quiet to clear my head.",
                "I didn’t realise how tired I was until I stopped.");
            if(rapport>=4)return Chat(2,"You’ve put me in a good mood. I’m glad you came by.",
                "I was hoping I’d see you today.",
                "Funny how quickly things get easier when you’re around.",
                "You always seem to catch me at the right moment.");
            var hobbies=role.Hobbies(person.Identity);
            return view.OnDuty?$"I’m keeping busy. After work I’d rather talk about {hobbies}.":
                $"I’ve been thinking about {hobbies}. It helps me unwind.";
        }
        string Reply(){
            if(topic==SocialTopic.Meet)return Chat(3,"Nice to meet you, too. What brings you to town?",
                "Are you staying long or just passing through?",
                "How are you settling in?",
                "Have you met anyone else around here yet?",
                "Good to meet you. What brought you this way?");
            if(topic==SocialTopic.Roots){
                if(CanConfide(lot,person,seat,view.Rapport,view.Stress))personal??=new(MarketDay);
                return hearts>=4?role.Confidence:role.Roots;
            }
            if(topic is SocialTopic.Left or SocialTopic.Right or SocialTopic.Prefer){
                var fork=StoryFork.For(person.Look);
                int choice=topic==SocialTopic.Prefer?fork.Prefer(person):topic==SocialTopic.Left?0:1;
                personal=personal! with{Choice=choice,Planned=MarketDay};
                var chosen=fork.Pick(choice);
                return "I’ll head to "+chosen.Destination+" the next evening I have free. "+
                    (StoryIssue(lot,person,chosen,out _)??"Stop by if you’re around.");
            }
            if(topic==SocialTopic.Supply){
                var idea=StoryFork.For(person.Look).Pick(view.Choice);
                return "Thanks, I’ve got the "+AnimalFood.Label(view.Offer).ToLowerInvariant()+". "+
                    (StoryIssue(lot,person,idea,out _)??"That’s everything I need.");
            }
            if(topic is SocialTopic.Progress or SocialTopic.Walking or SocialTopic.Join or SocialTopic.Outcome or SocialTopic.SharedOutcome){
                var idea=StoryFork.For(person.Look).Pick(personal!.Choice);
                if(topic is SocialTopic.Progress or SocialTopic.Walking)return view.Advice==AdviceStage.Walking
                    ?"I’m on my way to "+idea.Destination+". Walk with me?"
                    :StoryIssue(lot,person,idea,out _)??"I’ll head to "+idea.Destination+" when I have a free evening and a clear path.";
                if(topic==SocialTopic.Join){
                    personal=personal with{Done=MarketDay,Shared=true};
                    return "Here we are. I’m glad you came.";
                }
                personal=personal with{Told=true};
                return idea.Result+(personal.Shared?" "+idea.Together:"");
            }
            if(topic==SocialTopic.Skills)return person.Practice!.Report();
            if(topic==SocialTopic.Mood)return Feeling();
            if(last==Animals.ActiveTicks && topic!=SocialTopic.Apologise)return Chat(10,"Give me a moment.",
                "Hang on a second.",
                "One thing at a time.",
                "Let me catch up.");
            last=Animals.ActiveTicks;
            int amount=topic switch{
                SocialTopic.Apologise=>-rapport,SocialTopic.HighFive=>1,SocialTopic.Criticise=>-2,_=>2};
            rapport=Math.Clamp(rapport+amount,-12,12);
            return topic switch{
                SocialTopic.HighFive=>Chat(12,"Up here! That was a good one.",
                "Up high!",
                "There we go. Nice one!",
                "Ha, you nearly missed!"),
                SocialTopic.Pat=>Chat(13,"Gently, now. I just fixed my hair.",
                "Easy, I just got that fringe to sit right.",
                "That’s nice. Just don’t mess up my hair."),
                SocialTopic.Tickle=>Chat(14,"Ha! Just for a second, all right?",
                "You know I’m ticklish!",
                "Ha, all right, that’s enough."),
                SocialTopic.Shoulders=>Chat(15,"Right there. My shoulders have been so tight.",
                "That’s the spot. Thank you.",
                "A little higher… there. That helps."),
                SocialTopic.Criticise=>Chat(17,"That stung. I don’t want to be spoken to like that.",
                "That was unkind.",
                "I don’t find that funny.",
                "Please don’t talk to me that way."),
                SocialTopic.Apologise=>Chat(18,"Thanks for saying that. Let’s start again.",
                "I appreciate the apology.",
                "All right. Can we put it behind us?",
                "Thank you. I needed to hear that."),
                SocialTopic.Praise=>Chat(20,"I’m glad you stopped by. How’s your day been?",
                "I was hoping we’d get a minute together.",
                "You’ve made my day.",
                "I was just thinking of you. How have you been?"),
                _=>throw new InvalidOperationException()};
        }
        string words=Reply();
        person.Social??=new SocialMemory?[2];
        person.Social[seat]=new(view.Turn==int.MaxValue?1:view.Turn+1,rapport,last,cursors,MarketDay,personal);
        return words;
    }
}
