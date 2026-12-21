using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public enum AdviceStage { None,Question,Planned,Walking,Join,Result,Shared }
public sealed record PersonalStory(long Heard,int Choice=-1,long Planned=-1,long Done=-1,bool Shared=false,bool Told=false){
    internal bool Valid(long day)=>Heard>=0 && Heard<=day && Choice is >=-1 and <=1 &&
        (Choice<0?Planned==-1:Planned>Heard && Planned<=day) &&
        (Done==-1?!Shared && !Told:Choice>=0 && Done>Planned && Done<=day);
}

// Timber Road (TownChoices, 4bd0c2d32b0). Select by TownBackground.Voice, never by Riverside's roster order.
public sealed record Idea(string Reply,string Stop,string Result,string Join,string Together,
    Tile Material=Air,Tile Product=Air,bool Tea=false){
    internal bool Fishing=>Product==Perch;
    internal bool Accepts(Tile item)=>item!=Air && (Material==item || Fishing && item==FishingHook);
    internal int Interest=>Stop switch{
        "coffee1" or "coffee2" or "foyer" or "square"=>1,
        "wharf" or "tackle" or "boat" or "fish1" or "fish2"=>2,
        "moss" or "moss2" or "fruit" or "orchard" or "trail" or "cedar" or "cedar2"=>4,
        "quarry" or "ridge" or "shallows" or "riverSkips"=>8,
        _=>throw new InvalidOperationException(Stop)
    };
    public string Destination=>Stop switch{
        "fruit" or "orchard"=>"the orchard","coffee1" or "coffee2" or "foyer"=>"the inn",
        "wharf" or "boat"=>"the waterfront","tackle"=>"the fishing port","quarry"=>"the quarry",
        "moss" or "moss2"=>"a soft patch of woodland","trail"=>"the woodland trail",
        "fish1" or "fish2"=>"a clear fishing spot","cedar" or "cedar2"=>"the trees",
        "square"=>"the village square","shallows"=>"the shallows","ridge"=>"the ridge",
        "riverSkips"=>"the riverbank",_=>throw new InvalidOperationException(Stop)
    };
}

public sealed record StoryFork(string Subject,string Question,Idea Left,Idea Right){
    public Idea Pick(int choice)=>choice switch{0=>Left,1=>Right,_=>throw new ArgumentOutOfRangeException(nameof(choice))};
    public static StoryFork For(int look)=>Threads[TownBackground.For(look).Voice];
    internal bool Accepts(Tile item)=>Left.Accepts(item) || Right.Accepts(item);
    internal int Prefer(Tenant person){
        int voice=BitConverter.ToInt32(person.Identity.ToByteArray());
        int interests=TownBackground.For(person.Look).Interests;
        int Rank(Idea idea){
            if((interests&idea.Interest)==0)return -1;
            int slot=System.Numerics.BitOperations.TrailingZeroCount((uint)idea.Interest);
            return ((voice>>(slot*7))&127)*4-slot;
        }
        int a=Rank(Left),b=Rank(Right);
        return a==b?voice&1:a>b?0:1;
    }
    static readonly StoryFork[] Threads=[
        new("The plum labels","My brother found Mum’s old market labels. There’s a stack with nothing on them. What would you do with those?",
            new("Label this year’s plums.","fruit","We wrote the names of all the trees. My brother still calls the crooked one Captain.","Label plums","He liked your lettering.",Bark),
            new("Try a blind tea tasting.","coffee2","I put Mum’s labels under the cups. My brother guessed his own plum tea wrong.","Taste tea","I’ll let you pick the next tea.",Tea:true)),
        new("A seat for someone","Somebody saved me a seat when I was new. I’d like to do that for the next person off the ferry. Where would you wait?",
            new("At the wharf.","wharf","A woman with two cases sat down next to me. She’d been standing all the way upriver.","Watch ferries","Thanks for making room."),
            new("Keep a seat by the tea pot.","coffee1","I put a second cup out. A travelling baker took the hint and told me half her recipes.","Set out cups","You’re good at drawing people out.",Tea:true)),
        new("The old smith","The smith who left me the keys asked to see something I made without Dad’s help. What should I take?",
            new("Carve a fishing hook.","tackle","I carved a hook from a sliver of bone. The old smith couldn’t find the join. There isn’t one! It’s in the chest.","Carve a hook","You got the curve just right.",Bone,FishingHook),
            new("Look for a seam of colour.","quarry","A seam of blue ran through the rock. I’ve got an idea for an inlay now.","Study the rock","You saw the blue before I did.")),
        new("A cutting for your aunt","My aunt’s window box is empty. She says she can’t keep up with a garden now. Any ideas?",
            new("Look for a shady spot.","moss","I found moss like velvet. Now I know how much shade her box needs.","Check the shade","I told her you helped."),
            new("Start with a few seeds.","fruit","I sowed the seeds. My aunt’s already planning a little garden on the sill.","Sow seeds","She wants to name one after you.",Seeds)),
        new("An afternoon off","I keep filling my time off with chores. If I left the clinic and went straight past my front door, where should I stop?",
            new("Watch the birds on the trail.","trail","I watched a wren carry twice its weight in twigs and felt very glad I’d left the washing.","Watch wrens","I’m glad you spotted her nest."),
            new("Sit down for plum tea.","coffee2","I read a whole chapter before my tea went cold. I’d forgotten how much I like detective stories.","Share tea","Next chapter’s yours.",Tea:true)),
        new("Breakfast on the pier","Grandad wants to teach me one last trick. He’s given me a choice between finding the fish and catching them.",
            new("See how he reads the water.","boat","He knew where the shoal would turn before I saw a single fin. He watches the swallows.","Read water","We’ll know where to look now."),
            new("Try fishing with him.","fish1","I caught a perch! Grandad laughed when I tried his knot left-handed. I left the fish in the chest.","Try the hook","I think he liked having you there.",Seeds,Perch)),
        new("The old dog","That dog I brought over on the ferry is slowing down. I’m looking for a gentler walk for her.",
            new("Look for soft ground.","moss2","I found a soft path with no steps. Her paws will like it.","Check path","Let’s take her together next time."),
            new("Check the shady cedars.","cedar","Even at sunset it was cool under the trees. There’s a lovely spot for her to nap.","Find shade","You picked a good tree.")),
        new("Opening a stall again","I miss making things for a stall. I thought I’d try just one tray for the café. What would you like to see on it?",
            new("Something with fruit.","orchard","I tasted the berries. Too sharp to eat, just right for a tiny tart.","Taste fruit","You were right about the sour ones.",Berries),
            new("Try a tea pairing.","foyer","The tea seller let me smell every tin. Orange peel and shortbread. That’s my tray.","Choose tea","You have a nose for this.")),
        new("Supper with your dad","Dad says we’ve had the same supper every week since I took over the ferry. We’re due a change.",
            new("Catch something fresh.","fish2","Dad made me show him the knot twice. The perch is in the chest.","Try a knot","You’ll have to show him yours.",Seeds,Perch),
            new("Try a picnic by the boats.","wharf","I picked a spot where we could see the last boat come in. We stayed till the lights went out.","Pick a spot","You picked the quiet end.")),
        new("A meal for the neighbours","Remember the neighbours who filled my first pot? I want to cook for them all again. What should I start with?",
            new("Taste the apples.","fruit","I tried an apple. Lovely sharp bite. I think we’ll have crumble.","Taste an apple","Thanks for helping me choose.",Apple),
            new("Bring everyone to the square.","square","I asked around the square. Six people offered to help. I’ll need a bigger kitchen.","Plan supper","You got them talking.")),
        new("Seeds for your sister","I’m putting together a parcel for my sister’s farm. She’s trying to grow a windbreak this year.",
            new("Check how cedars grow.","cedar2","The cedars bend together when the wind picks up. I’ll tell her to leave a little room.","Study cedars","You saw the gap I missed."),
            new("Ask at the orchard.","orchard","The orchard keeper knows which trees survived the last storm. I’ll tell my sister to try those.","Ask about storms","I’m glad you asked about the roots.")),
        new("The old survey","My first map of the town turned up at the hall. Want to know what’s changed most since the flood? Where shall I start?",
            new("Check the old ford.","shallows","I measured the ford against the old stepping stones. The channel’s moved a whole cart width.","Check ford","Good thing you checked my sums."),
            new("Ask around the square.","square","Nobody agreed where the old path ran. Then a child showed me the line of worn stones.","Trace path","You saw the bend too, right?")),
        new("The mill crew","I want to make something for the people who put me up when I was new. Something for their break room.",
            new("Study the tea house stools.","coffee1","I measured a low stool. The crew can sit down in muddy boots without ruining the cushions.","Measure seats","Thanks for holding the tape."),
            new("Look for a peg rail.","cedar","There’s a fallen branch with six good forks. Just right for their coats.","Choose wood","You’ve got an eye for timber.")),
        new("The old riverbed","I think there’s a bend in the old riverbed that nobody else has noticed. I’d like to draw it from dry land first.",
            new("Try the ridge.","ridge","You can see a dark ribbon from the ridge. It almost doubles back on itself.","Sketch river","Your sketch caught the bend."),
            new("Follow the bank instead.","riverSkips","I followed the pale stones along the bank. They turn inland right where I thought they would.","Follow stones","I liked walking that stretch with you.")),
        new("Something for Lex","Lex sat with me sorting watch screws for weeks. I’d like to make something for his workshop. What would suit him?",
            new("A clock with a stone dial.","quarry","I found slate thin enough for a dial. I’ll leave the little stripe of gold at twelve.","Pick slate","Your find was worth the dust."),
            new("A quiet wooden chime.","cedar2","Two pieces of cedar made a soft knock. Just enough to tell Lex when to put the saw down.","Try chimes","I can still hear our little duet.")),
        new("The lantern club","The Order wants a new lantern design. We’ve gone through an entire pot of glue and still haven’t picked a shape.",
            new("Watch the boats go by.","boat","The reflection under a boat looked like a second hull. I want the light to sit between those two shapes.","Watch boats","I liked your idea for the sails."),
            new("Try a bird silhouette.","trail","A swallow flew right across the light. One folded corner makes the fork in the tail.","Watch birds","We both saw the same shape."))];
}
