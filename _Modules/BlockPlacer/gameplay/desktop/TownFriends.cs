using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    static (string Subject,string Start,string Guess,string End) TableStory(EveningOffer offer,int look)=>
        ((offer.Day+look+offer.Look)%3) switch{
            0=>("the growl in the kitchen","Something growled under the table.","A bear?","My stomach. I’d skipped lunch."),
            1=>("the midnight visitor","Three taps at my window. Then three more.","A ghost?","A branch. I let it in anyway."),
            _=>("the singing well","I heard a whistle from the bottom of the well.","An echo?","A frog. It knew the whole tune.")
        };
    static void Yesterday(EveningOffer offer,string line,Action<string,string,Response[]> ask,Action<string,string> answer){
        Response Reply(string label,string words)=>new(label,()=>answer(words,label));
        ask(line,"Last night with "+offer.Name,offer.Watching?
            [Reply("One very busy trout.",offer.First?"I owe "+offer.Name+" an apology. I was counting tails.":"I knew you’d spotted that nick too."),
             Reply("I counted three.",offer.First?"Three! I’m glad someone else saw them.":"Then next time I’m watching the fins instead.")]:
            [Reply("You two tell a good story.",offer.First?"It helps to have someone who guesses wrong on purpose.":"It took practice to keep a straight face."),
             Reply("I knew the ending too.",offer.First?"And you still stayed for it. Thank you.":"So there were two of us trying not to laugh.")]);
    }
    static void TalkAboutFriends(TownFriend[] friends,long day,Action back,
        Action<string,string,Action,Response[]> present){
        if(friends.Length==0){
            present("I'd like to get to know the neighbours. It's easier when we have a little time off together.",
                "Who do you spend time with?",back,[new("Back to choices",back)]);
            return;
        }
        void Visit(int index){
            var (name,memory)=friends[index];
            string when=(day-memory.Day) switch{0=>"Today",1=>"Yesterday",var n=>$"{n} days ago"};
            string bond=memory.Bond switch{1=>"Getting acquainted",<4=>"Good company",<8=>"Friends",_=>"Close friends"};
            string line=memory.Recent switch{
                SharedMoment.Fishing=>$"{name} and I landed a perch at the wharf. We both reached for the line at once!",
                SharedMoment.Trout=>$"{name} and I like to watch the water by the wharf at dusk. You can see the fins catch the light.",
                SharedMoment.Bread=>$"{name} and I split a loaf. We talked so long the last piece went hard.",
                SharedMoment.Star=>$"We cut a star for the night market. {name} held the paper up so I could see the light through it.",
                SharedMoment.Leaf=>$"{name} and I cut a leaf for the night market. It looked like it was turning in the breeze.",
                _=>$"I pulled up a chair beside {name}. It's nice having someone to talk to between shifts."
            };
            void Remember(){
                string first=memory.First switch{
                    SharedMoment.Fishing=>"We stood a couple of paces apart at the wharf. I was so worried we'd tangle our lines.",
                    SharedMoment.Trout=>"We stood at the edge of the deck looking for ripples. Neither of us wanted to leave first.",
                    SharedMoment.Bread=>"We shared a loaf. I broke it in two and waited to see which half they'd pick.",
                    SharedMoment.Star=>"We held a paper star up to a lantern. I still remember the points of light on our hands.",
                    SharedMoment.Leaf=>"We folded the paper in half to cut a leaf. Opening it up was the best part.",
                    _=>"Just the two of us at a table. We kept thinking of one more thing to say."
                };
                present(first,$"My first break with {name}",()=>Visit(index),[new("Back to friends",()=>Visit(index))]);
            }
            Response next=index+1<friends.Length?new("Who else do you spend time with?",()=>Visit(index+1)):
                new("Back to choices",back);
            present(line,$"{name}   ·   {bond}   ·   {when}",index==0?back:()=>Visit(index-1),
                [new($"How was your first break with {name}?",Remember),next]);
        }
        Visit(0);
    }
}
