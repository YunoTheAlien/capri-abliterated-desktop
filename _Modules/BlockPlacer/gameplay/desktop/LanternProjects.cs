using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    // One script for the solo and shared Town portrait panels. Keep the
    // question and answer together so recall uses the original choice.
    static void LanternStory(LanternTalk? talk,Action back,Action<LanternTalk,int> answer,
        Action<string,string,Response[]> show){
        void Note(string line,string title)=>show(line,title,[new("Back to choices",back)]);
        if(talk==null){Note("Could you come a little closer?","Lantern night");return;}
        var art=LanternDesign.For(talk.Artist);
        string helper=art.Helper;
        string frame=talk.HelperTown is {} place?$"Ask {helper} in {place} for a frame.":
            $"Ask {helper} for a frame once they've settled here.";
        string maker=talk.Other<0?"":Valley.TownNames[talk.Other];
        string name=art.Shape(talk.Pattern);
        string title="Lantern night";
        SharedStory scene;
        switch(talk.Scene){
            case LanternScene.Introduction:
                Note("Let's get to know each other a little better first. I have something in mind for the market.",
                    talk.Chats==1?"One more conversation":$"{talk.Chats} more conversations");return;
            case LanternScene.Invite:
                title=art.Story;
                if(talk.Material==Tile.Air && talk.Answer<0){
                    Note("I’d love your help on market night. Bring a lantern shade or one sheet of bark paper.",title);return;
                }
                scene=new("Would you make a lantern with me for market night?",[
                    (talk.Material==Tile.LanternShade?"Give a lantern shade":"Give one sheet of bark paper",frame+" I’ll keep this flat."),
                    ("Another time.","There’s no hurry. Come back when you’re ready.")]);break;
            case LanternScene.Help:
                title=$"A frame for {maker}";
                if(talk.Material==Tile.Air && talk.Answer<0){
                    Note("Bring me a lantern frame. Tie two sticks together with fibre at a work table.",title);return;
                }
                scene=new($"Shall I fit your frame to {maker}’s lantern?",[
                    ("Give a lantern frame",$"Hold it there. One knot and it's ready. Tell {maker}."),
                    ("I can't stay.","We can try again tomorrow.")]);break;
            case LanternScene.Pattern:
                title=art.Story;
                scene=new("The frame held! Which shape should we cut into the paper?",[
                    ($"Cut the {art.First}.",$"I'll cut the {art.First}. Look for it at the market at dusk."),
                    ($"Cut the {art.Second}.",$"Let's make the {art.Second}. Come to the market on lantern night.")]);break;
            case LanternScene.Waiting:
                title=frame;
                scene=new("I've cut the paper to size. Any word about our frame?",[
                    ($"I'll find {helper}.",frame+" Two sticks and some fibre should do it."),
                    ("It'll have to wait.","That's fine. I'll keep it flat under a book.")]);break;
            case LanternScene.Thanks:
                title="A thank-you gift   ·   "+Label(art.Gift);
                if(talk.Material==Tile.Air){
                    if(talk.Answer>=0){Note("Thank you for helping. I’ll remember our "+name+".","You  /  No gift needed");return;}
                    show(talk.Limit switch{
                        LanternLimit.Fed=>"Come back when you’re hungry. I’d like to thank you with something to eat.",
                        LanternLimit.Full=>"Make a little room in your bag and come back when you’re ready.",
                        _=>"I’d like to thank you properly. I’m waiting for some spare supplies. Can you come back later."},
                        "Waiting for "+Label(art.Gift),
                        [new("Another time",back),new("No gift needed",()=>answer(talk,1))]);return;
                }
                scene=new(art.Origin+(talk.Store==null?" I have one with me.":" There’s an extra one in my chest.")+" Would you like it?",[
                    ("Thank you. I'll take it.",$"It's yours. I'll remember our {name}."),
                    ("Please keep it.","I'll save it for someone who needs it. Thanks for helping.")]);break;
            case LanternScene.Cuttings:
                title=$"Our {name} lantern";
                scene=new("We should keep the paper cuttings. What could I do with them?",[
                    ("Make a bookmark.","I'll tuck it into my favourite page."),
                    ($"I’ll take a note to {helper}.",$"Here’s a paper bird for {helper}. I wrote my thanks under its wing.")]);break;
            case LanternScene.Deliver:
                title=$"A note from {maker}";
                scene=new($"Did {maker} send you? I recognise that fold.",[
                    ("Give the paper bird.","Oh, there’s a note under its wing! I’ll keep it by the window."),
                    ("Another time.","No rush. I’ll be here.")]);break;
            case LanternScene.Shared:
                Note("I spoke with your travelling companion about the lanterns today. Let’s catch up tomorrow.",title);return;
            case LanternScene.Display:
                Note($"Our {name} is ready. Look for it when the lanterns go up at the village market.",
                    "Book lantern night at the market sign");return;
            case LanternScene.Done:
                Note($"I still remember our {name} glowing at the market. Thank you for making it with me.",art.Story);return;
            default:
                Note("I'm keeping to myself today. Let's leave the paper here for now.","A quiet evening");return;
        }
        if(talk.Answer>=0){
            var option=scene.Options[talk.Answer];
            Note(option.Answer,"You  /  "+option.Line);return;
        }
        Response Pick(int i)=>new(scene.Options[i].Line,()=>answer(talk,i),
            talk.Scene==LanternScene.Pattern?3+2*talk.Artist+i:null,Item:talk.Scene==LanternScene.Cuttings?i==0?Tile.PaperBookmark:LanternDesign.Note(talk.Artist):i==0?talk.Material:Tile.Air);
        if(talk.Scene==LanternScene.Cuttings && talk.Limit==LanternLimit.Full){
            show("Make room for a paper bird if you’d like to take a note. Or I could keep a bookmark.",title,
                [Pick(0),new("Another time",back)]);return;
        }
        show(scene.Question,title,[Pick(0),Pick(1)]);
    }
}
