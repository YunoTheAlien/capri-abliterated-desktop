using System.Windows;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.ConversationAction;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal sealed partial class SharedWindow
    {
        readonly TownDialogue town=new();
        TownChoice? pendingTalk;
        bool asking=>pendingTalk!=null;
        internal TownVisit? Visit {get;private set;}
        void ClearConversation(){
            if(town.Current!=null || asking)town.Close(stage);
            pendingTalk=null;Visit=null;hud.Visibility=Visibility.Visible;
        }
        void LeaveConversation(){
            ClearConversation();
            if(IsVisible && !IsActive)Pause();else Resume();
        }
        void BeginConversation(Guid who){
            shade.Child=null;shade.Visibility=Visibility.Visible;ReleaseInput();
            stopPending=false;
            town.Begin(LeaveConversation);
            Ask(new(who,ConversationAction.Greet));
        }
        void Ask(TownChoice next){
            if(asking || ending)return;
            pendingTalk=next;town.WaitForHost();
            Queue(new(PlayAction.Converse,Choice:next));
        }
        void Respond(TownChoice action,PlayResult result){
            pendingTalk=null;
            if(result.Status==PlayStatus.Applied && action.Action==Demonstrate){LeaveConversation();return;}
            if(result.Status==PlayStatus.Applied && action.Action is Welcome or TakeHome or SelectHome){
                LeaveConversation();Hint("Right-click level ground to place the letterbox");return;
            }
            var next=result.Visit;
            if(next==null && Visit==null){LeaveConversation();return;}
            var state=Visit=next??Visit!;
            var person=state.Portrait();
            var story=stories[state.Look%16];
            string first=Valley.TownNames[state.Look%16];
            string gift=Label(Valley.Favourite(person));
            Guid id=state.Id;
            hud.Visibility=Visibility.Collapsed;
            void Back()=>LeaveConversation();
            void Show(string place,string line,Action back,Action? more,bool menu,string cue,SocialKeys? keys,
                int reaction,OutingKind? trip,params Response[] rows){
                if(menu && reaction<0 && state.Topic==null && state.Chat!=null)reaction=state.Chat.Reply;
                town.Show(stage,world,SaveConversation,0,state.Married,state.Day,Snapshot!.Self.Y<=Valley.GroveRoof+1,state.Festival,
                    person,place,line,back,more,menu,cue,reaction,trip,keys,rows);
            }
            void End(string text,string cue,int reaction=0,SocialKeys? keys=null,string? place=null,OutingKind? trip=null,Tile received=Tile.Air)=>
                Show(place??story.Place,text,Back,Social,false,cue,keys,reaction,trip,new Response("Continue",Back,Item:received));
            void Answer(bool yes)=>Ask(new(id,Reply,state.Date?yes?TownReply.Date:TownReply.Friends:yes?TownReply.Accept:TownReply.Talk));
            void Give()=>Ask(new(id,Gift));
            void Personal()=>Show(story.Place,Introduction(story,state.Date,state.Dates>0),Social,Social,false,
                state.Dates>0?"I was hoping you'd come by.":"Have a moment?",null,-1,null,
                new(state.Date?"Let's go":story.Reply,()=>Answer(true)),new(state.Date?"As friends":"Just talk",()=>Answer(false)));
            Response? Evening()=>Together(state.Look,state.Evening,offer=>Ask(new(id,AfterWork,Evening:offer)),Chat,
                (line,rows)=>Show(TownRole(first),line,Chat,null,false,"After work",null,-1,null,rows));
            void Chat()=>TownChat(state.Look,state.Topic,state.Chat,state.Greeting,Back,state.CanGive?Give:null,
                (question,reply)=>Ask(new(id,Daily,Option:reply,Question:question)),ActivityChoice(),
                (line,cue,reaction,keys,rows)=>Show(TownRole(first),line,Back,Social,false,cue,
                    keys with{Company=Evening()},reaction,null,rows));
            void ShowDrill(bool magic)=>Ask(new(id,Demonstrate,Option:magic?1:0,Plan:state.Plan));
            void Practice(){
                Show(TownRole(first),"Ask for a demonstration",Social,Chat,true,
                    "",new(null,Service:new("Ask about today",Work)),-1,null,
                    new("Sword",()=>ShowDrill(false)),new("Magic",()=>ShowDrill(true)),
                    new("",null),new("Back",Social));
            }
            void StoryBook()=>TellStory(person,0,Social,(line,title,rows)=>
                Show("My story",line,Social,null,false,title,null,-1,null,rows));
            void Requests()=>OpenCounter(null);
            void OpenCounter(Action? sellBack){
                if(state.Work?.Counter is not {} counter){Social();return;}
                RequestMenu(counter,Social,choice=>Ask(new(id,ConversationAction.Counter,Purchase:choice)),
                    (line,cue,menu,back,keys,rows)=>Show(story.Place,line,back,null,menu,cue,keys,-1,null,rows),sellBack);
            }
            void Speak(SocialRequest request)=>Ask(new(id,SmallTalk,Social:request));
            void Social(){
                var view=state.Social??new(0,0,state.Work!=null);
                Show(TownRole(first),SocialOpening(first,state.Look,state.Hearts,view),Chat,Chat,true,"",
                    new(state.CanGive?Give:null,state.Memories.Any(i=>i>=0)?()=>Memories(0):null,
                        Topic:state.Social==null?null:FirstTopic(view,state.Hearts,Speak),
                        Company:Evening(),
                        Advice:AdviceOption(state.Look,view,Speak,Social,(line,cue,back,rows)=>
                            Show(TownRole(first),line,back,null,false,cue,null,-1,null,rows)),
                        Personal:state.Wait==0?new(state.Date?"Ask on a date":"Just talk",Personal):null,
                        House:state.Home==null?null:House,Story:StoryBook,Friends:()=>Ask(new(id,Neighbours)),
                        Listen:state.Hearts<4 || view.Rapport<0?null:()=>ListenTo(first,Social,(line,cue,rows)=>
                            Show(TownRole(first),line,Social,null,false,cue,new(null,Listening:true),-1,null,rows)),
                        Project:()=>Ask(new(id,Lantern)),Requests:state.Work?.Counter!=null?Requests:null,
                        Relationship:RelationshipChoice(state.Married,state.Date,state.Hearts,
                            ()=>Ask(new(id,state.Married?Separate:Propose)),Social,
                            (line,rows)=>Show(story.Place,line,Social,null,false,"Just the two of us.",null,-1,null,rows))),-1,null,
                    new(state.Plan==null?"Make plans":"View plans",Plans),
                    new(state.Gifted?"Gift given":state.CanGive?"Give "+gift:"No favourite in bag",state.CanGive?Give:null,
                        Item:state.CanGive?Valley.Favourite(person):Tile.Air),
                    state.CanPractise?new("Practice",Practice):new("Ask about today",Work),new("Back",Chat));
            }
            void House(){
                if(state.Home is not {} home){Social();return;}
                Housing(home,state.Work!=null,(place,line,back,more,menu,cue,rows)=>
                    Show(place,line,back,more,menu,cue,null,-1,null,rows),
                    Social,Chat,new(state.Plan==null?"Make plans":"View plans",Plans),
                    ()=>Ask(new(id,home.Stage==HomeStage.Carried?SelectHome:TakeHome)),
                    offer=>Ask(new(id,HelpHome,Supply:offer.Item,Count:offer.Count,Address:home.At,Bill:home.Bill)));
            }
            void Work(){
                if(state.Work is not {} shift){
                    Show(state.Break?.Place??TownRole(first),OffDuty(state.Break),Social,Chat,true,
                        state.Break?.Task??"Between jobs",null,-1,null,new("",null),
                        new(state.Plan==null?"Make plans":"View plans",Plans),ActivityChoice()??new("Keep talking",Chat),new("Back",Social));
                    return;
                }
                var service=shift.Stalls is {} board?FestivalKeys(board,Work,order=>Ask(new(id,Stall,Trade:order)),
                    (line,title,menu,back,rows)=>Show(board.Name,line,back,null,menu,title,null,-1,null,rows)):
                    ServiceKeys(shift,Work,offer=>Ask(new(id,Commission,Service:offer)),
                    (cue,line,rows)=>Show(shift.Place,line,Work,null,false,cue,null,-1,null,rows));
                if(shift.Counter!=null)service=(service??new SocialKeys(null)) with{Requests=Requests};
                if(shift.Tea!=null)service=(service??new SocialKeys(null)) with{Special=new("Garden brew",()=>Ask(new(id,Brew)))};
                if(shift.Special is {} offer)service=(service??new SocialKeys(null)) with{
                    Special=new(SpecialLabel(offer),()=>Ask(new(id,Special)))};
                if(shift.Pets is {} pets)service=(service??new SocialKeys(null)) with{Special=new("Trained creatures",()=>
                    ShowPets(pets,Work,quote=>Ask(new(id,Adopt,Pet:quote)),
                        (line,cue,rows)=>Show(shift.Place,line,Work,null,false,cue,null,-1,null,rows)))};
                if(shift.Joinery!=null)service=(service??new SocialKeys(null)) with{
                    Topic=new("How’s the market shelf coming along?",()=>Ask(new(id,Joinery)))};
                Show(shift.Place,ShiftReply(shift),Social,Chat,true,VillagePlan.Roles[state.Job]+"   ·   "+shift.Town,service,-1,null,
                    ShiftChoice(shift,()=>Ask(new(id,Supply,Supply:shift.Needed,Count:shift.Count)),()=>OpenCounter(Work)),
                    new(state.Plan==null?"Make plans":"View plans",Plans),ActivityChoice()??new("Keep talking",Chat),new("Back",Social));
            }
            void Memories(int offset){
                var entries=new List<Response>();
                void Return()=>Memories(offset);
                int trips=sharedStories.Length;
                for(int i=0;i<state.Memories.Length;i++){
                    if(state.Memories[i] is not (0 or 1) && !(state.Memories[i]==2 &&
                        (OutingKind)i is OutingKind.Fishing or OutingKind.Tea))continue;
                    OutingKind? trip=i<trips?(OutingKind)i:null;
                    TownActivity? activity=i>=trips?(TownActivity)(i-trips):null;
                    var (title,script)=trip is {} outing?(Valley.OutingName(outing),sharedStories[i]):ActivityStory(activity!.Value);
                    var answer=script.Options[state.Memories[i]];
                    int face=state.Memories[i];
                    entries.Add(new(title,()=>Show(title,answer.Answer,Return,Social,false,"You  /  "+answer.Line,
                        new(null,Activity:activity),face,trip,new Response("Back to memories",Return))));
                }
                var rows=entries.Skip(offset).Take(3).ToList();
                rows.Add(entries.Count>offset+3?new("More memories",()=>Memories(offset+3)):new("Back",Social));
                Show("Our memories","Remember when we spent the afternoon together?",offset>0?()=>Memories(offset-3):Social,Chat,
                    true,"Revisit your last reply to each activity.",null,-1,null,[..rows]);
            }
            Response? ActivityChoice(){
                if(state.Offer is not {} offer)return null;
                var (title,lines)=ActivityStory(offer.Kind);
                Response Option(int i)=>new(lines.Options[i].Line,()=>Ask(new(id,Activity,Offer:offer,Option:i)));
                var prompt=ActivityPrompt(offer,lines.Question);
                return new(title,()=>Show(title,prompt.Line,Chat,null,false,prompt.Cue,new(null,Activity:offer.Kind),-1,null,
                    offer.Ready?[Option(0),Option(1)]:[new Response("Back",Chat)]),Item:offer.Need);
            }
            void Plans(){
                if(state.Plan is not {} plan){
                    void Book(OutingKind kind)=>Ask(new(id,Invite,Kind:kind));
                    Show(TownRole(first),"Let's meet tomorrow. Where shall we go?",Social,Chat,true,"Come back during the next village day.",
                        null,-1,null,new("Tea at home",()=>Book(OutingKind.Tea)),new("Fishing pier",()=>Book(OutingKind.Fishing)),
                        new("Glowpool mine",()=>Book(OutingKind.Glowpool)),new("Another time",Social));
                    return;
                }
                string place=Valley.OutingName(plan.Kind);
                string name=state.Companion??"Travelling neighbour";
                bool today=state.Day==plan.Day,here=plan.Who==id;
                if(!today || !here){
                    Show(TownRole(first),place+"   ·   "+name+"   ·   "+(today?"Today":"Tomorrow"),Social,Chat,true,
                        "Talk to "+name+" on the day.",null,-1,null,new("Keep plans",Social),
                        new("Cancel plans",()=>Ask(new(id,Cancel,Plan:plan))),new("",null),new("Back",Social));
                    return;
                }
                void Join(){
                    if(!state.Walking){Ask(new(id,Meet,Plan:plan));return;}
                    if(!state.Ready){Back();return;}
                    var script=sharedStories[(int)plan.Kind];
                    Response Option(int i)=>new(script.Options[i].Line,()=>Ask(new(id,Finish,Option:i,Plan:plan,Tea:state.Tea)));
                    Show(place,script.Question,Plans,null,false,"A moment together",null,-1,plan.Kind,
                        (state.CanCast && plan.Kind==OutingKind.Fishing || state.Tea!=null && plan.Kind==OutingKind.Tea)
                            ?[Option(0),Option(1),Option(2)]:[Option(0),Option(1)]);
                }
                string prompt=!state.Walking?"Ready to go together?":state.Ready?"I'm glad you came.":"Stay beside me for a little while.";
                string label=!state.Walking?"Join outing":state.Ready?"Spend time together":"Keep walking";
                Show(place,state.Reason??name+"   ·   "+(today?"Today":"Tomorrow"),Social,state.CanPractise?Social:Chat,false,
                    prompt,state.CanPractise?new(null,Practice:ShowDrill):null,-1,plan.Kind,
                    new(label,Join),new("Cancel plans",()=>Ask(new(id,Cancel,Plan:plan))));
            }
            if(next==null){
                // A shift or the other explorer can change stock while
                // the offer is open. Refresh once without retrying a spend.
                if(action.Action==Brew && action.Cup!=null){Ask(new(id,Brew));return;}
                if(action.Action==Special && action.Order!=null){Ask(new(id,Special));return;}
                Show(story.Place,action.Action==Invite?"I can't make that time. Let's check our plans again.":
                    "Things have changed since we started talking. Come find me again in a moment.",Back,null,false,
                    "Let's try again later.",null,-1,null,new Response("Continue",Back));return;
            }
            if(state.Home is {Stage:HomeStage.Arrival} arrival){
                Show(arrival.Town,ArrivalLine(arrival.Design),Back,null,false,"I've come to stay, if there's room.",null,-1,null,
                    new("Take home plan",()=>Ask(new(id,Welcome))),new("Later",Back));return;
            }
            switch(action.Action){
                case Joinery:
                    if(state.Work?.Joinery is not {} news){Back();break;}
                    Show(state.Work.Place,news.Words,Work,null,false,news.Title,null,-1,null,
                        new Response("Back to work",Work,Item:news.Cargo));
                    break;
                case AfterWork:
                    if(state.Spoken is {} tale)Yesterday(action.Evening!,tale,
                        (line,cue,rows)=>Show(TownRole(first),line,Back,Social,false,cue,null,-1,null,rows),
                        (line,cue)=>End(line,cue));
                    else Back();
                    break;
                case SmallTalk:
                    if(state.Social==null || state.Spoken==null){Social();break;}
                    SocialReplies(state.Look,state.Social,state.Hearts,action.Social!,state.Spoken,Speak,StoryBook,Social,
                        (line,cue,back,rows)=>Show(TownRole(first),line,back,null,false,cue,null,-1,null,rows));
                    break;
                case Adopt:
                    End("Take good care of "+action.Pet!.Name+".","Added to Tames",place:state.Work?.Place);
                    break;
                case Special:
                    if(state.Work?.Special is not {} offer){Back();break;}
                    if(action.Order is {} paid)End(SpecialReply(paid),SpecialReceipt(paid),place:state.Work.Place);
                    else ShowSpecial(offer,Work,()=>Ask(new(id,Special)),order=>Ask(new(id,Special,Order:order)),
                        (line,cue,rows)=>Show(state.Work.Place,line,Work,null,false,cue,null,-1,null,rows));
                    break;
                case Brew:
                    if(action.Cup is {} cup)End(BrewReply(cup),BrewReceipt(cup),place:state.Work!.Place);
                    else GardenBrew(state.Work!.Tea!,Work,()=>Ask(new(id,Brew)),order=>Ask(new(id,Brew,Cup:order)),
                        (line,cue,rows)=>Show(state.Work.Place,line,Work,null,false,cue,null,-1,null,rows));
                    break;
                case ConversationAction.Counter:
                    Show(story.Place,CounterReceipt(action.Purchase!),Social,null,false,
                        $"{state.Work!.Counter!.Coins} festival coins",null,0,null,new Response("Back to requests",Requests));break;
                case Stall:
                    var board=state.Work!.Stalls!;
                    Show(board.Name,FestivalReceipt(board,action.Trade!.Slot),Work,null,false,
                        $"{board.Coins} festival coins",null,0,null,new Response("Back to trader",Work));
                    break;
                case Neighbours:
                    TalkAboutFriends(state.Friends!,state.Day,Social,(line,title,back,rows)=>
                        Show("Friends",line,back,null,false,title,null,-1,null,rows));
                    break;
                case Lantern:
                    LanternStory(state.Lantern,Social,(quote,i)=>Ask(new(id,Lantern,Option:i,Lantern:quote)),
                        (line,title,rows)=>Show("Lantern night",line,Social,null,false,title,null,-1,null,rows));
                    break;
                case Commission:
                    var service=action.Service!;
                    End(ServiceReply(service.Product),ServiceReceipt(service),place:state.Work!.Place);break;
                case Propose:End(CommitmentReply(false),CommitmentCue(false));break;
                case Separate:End(CommitmentReply(true),CommitmentCue(true),-1);break;
                case HelpHome:End("Thank you! I'll put that towards the house.",
                    $"Home supplies   ·   {action.Count} × {Label(action.Supply)}",place:VillagePlan.Names[state.Home!.Design]);break;
                case Daily:Chat();break;
                case Reply:
                    string line=action.Reply switch{TownReply.Date=>"Let's go",TownReply.Friends=>"As friends",
                        TownReply.Talk=>"Just talk",_=>story.Reply};
                    End(ReplyLine(story,first,action.Reply,state.Received),"You  /  "+line,Reaction(action.Reply),
                        action.Reply==TownReply.Date?null:new(null,Offer:ActivityChoice()),received:state.Received);break;
                case Gift:Chat();break;
                case Supply:End("That's just what I needed. I'll use it on my next shift.",
                    $"You delivered {action.Count} × {Label(action.Supply)}",place:state.Work?.Place);break;
                case Activity:
                    var kind=action.Offer!.Kind;
                    var (title,lines)=ActivityStory(kind);
                    var answer=lines.Options[action.Option];
                    Show(title,answer.Answer,Back,Social,false,"You  /  "+answer.Line,new(null,Activity:kind),
                        action.Option,null,new Response("Back",Back,Item:action.Offer.Product));break;
                case Invite:Plans();break;
                case Cancel:Social();break;
                case Meet:if(state.Reason==null)Back();else Plans();break;
                case Finish:
                    var trip=action.Plan!.Kind;
                    var reply=sharedStories[(int)trip].Options[action.Option];
                    End(reply.Answer,"You  /  "+reply.Line,action.Option,place:Valley.OutingName(trip),trip:trip);break;
                default:
                    if(state.Plan is {} p && p.Day==state.Day && p.Who==id)Plans();else Chat();
                    break;
            }
        }
    }
}
