namespace BlockPlacer.Workshop;

internal sealed partial class TownLife
{
    void ChangeHearts(Resident p,int amount){
        int before=p.Hearts;
        p.Friendship=Math.Clamp(p.Friendship+amount,0,160);
        if(p.Hearts!=before)Told[p.Id]=0;
    }
    void ChatWith(Resident p){
        if(p.Spoke==Day)return;
        p.Spoke=Day;
        ChangeHearts(p,1);
    }
    // Draw once per slot, including protected residents, so talking to one neighbour
    // cannot reroll another. An NPC visit is independent of the player's company.
    internal void CloseDay(){
        var rolls=new Random(unchecked(HeartSeed+Day*104729));
        foreach(var p in People){
            bool fade=rolls.Next(5)==0;
            int last=Math.Max(Math.Max(p.Spoke,p.LastHelp),Math.Max(p.LastGift,p.LastOuting));
            if(fade && last<Day-1)ChangeHearts(p,-4);
        }
    }

    // Keep the original three passages at introduction, one heart and four hearts.
    static readonly (string beginning,string later,string close)[] Stories=[
        ("I kept the first price tag I wrote. I’d put the decimal in the wrong place. Every plum went in ten minutes.",
         "Vas noticed the mistake. He bought the last basket and brought it back as jam.",
         "I keep a jar under the counter for him now. The old tag is still tied around its neck."),
        ("When I took over the tea house the kettle had a split handle. I wrapped it in an old apron.",
         "The patch lasted through three winters. Then a regular carved me a new handle out of plum wood.",
         "See that dark strip in the wood? It’s a little of the old apron. I asked him to leave it there."),
        ("My first commission was a bell for the ferry. It sounded like a spoon hitting a bucket.",
         "I tried six different alloys before Justin told me he liked the first one. He could hear it through fog.",
         "I hear that bell from the forge at dawn. Best sound in town, though I’d never say that to Justin."),
        ("I was going to pull up the mint behind the cottage. It had taken half the path.",
         "Kora took six cuttings to the glasshouse. Even the smallest one put down roots.",
         "The brew tastes a little different in each season. See if you can pick out the first frost."),
        ("I learned to bandage a wrist on a roll of old maps. The river bend was my mark for the thumb.",
         "The first fisher I treated asked for the map afterwards. She’d spotted a channel she hadn’t tried.",
         "Every spring she brings me the first little silver fish from that channel. I still keep the map."),
        ("My float vanished under the pier on my first day. I fought that fish for an hour.",
         "It turned out to be a mooring rope. Justin cut the hook loose and never said a word.",
         "He still checks the ropes when I walk past. I’ve started bringing him a spare hook."),
        ("A little dog used to wait by the clinic at closing time. No collar. Always one wet paw.",
         "I followed her to the sawmill. She was stepping through the same puddle to get there.",
         "The mill crew put a plank over the puddle. She walks around it to splash through anyway."),
        ("I smashed three cups on my first shift. Vas handed me a broom and a box for the pieces.",
         "We set the blue pieces into a tray. It’s heavy, so I take it out with both hands.",
         "It’s the only tray I’ve never dropped. I’ll bring your tea on it next time."),
        ("There’s a notch in the rail where my father marked my height. I had to stand on a crate to see the water.",
         "When we replaced the rail I saved that bit of wood. It fits the cabin window perfectly.",
         "On rough mornings I put my hand on the notch. It feels like he’s still at the helm."),
        ("The first batch I brewed was so bitter I hid the pot behind the flour sacks.",
         "Clover found it and added a handful of bruised mint. We drank the whole pot after closing.",
         "I use a little less mint these days. The last cup always goes to Clover."),
        ("I carried my first seedlings across the bridge in a lunch tin. I forgot to take the sandwiches out.",
         "The bread went soggy, but the roots stayed damp. Clover planted every one.",
         "We still share a sandwich when we take cuttings. This time I pack two tins."),
        ("The first meeting I chaired had one visitor. He wanted a bench in the square.",
         "When the bench went in, people started talking there. We got more ideas in an afternoon than in a month at the hall.",
         "I take my notebook outside now. There’s a blank page waiting for your idea."),
        ("I can tell which boards came from the hollow by the little knots in pairs. They look like eyes.",
         "I carved a bird around one pair and left it by the tea house. Someone gave it a tiny scarf.",
         "Now I leave a bird there every winter. I’ve never caught the knitter at work."),
        ("My first dive was right under the ferry. I came up with a pocketful of ordinary stones.",
         "One stone had a spiral under the mud. Ren lent me a lens to see the little chambers.",
         "I put it on the sill where the tide reaches. When it’s wet, the whole spiral shines."),
        ("I once set every clock in the shop to the ferry bell. All of them ended up seven minutes slow.",
         "Justin had stopped to let a family of ducks cross. I’d spent all morning adjusting springs.",
         "I left one clock seven minutes slow. When it rings, I know it’s time to take a break."),
        ("I used to cut stars into the paper before I knew how to keep the frame straight.",
         "One lantern leaned so far it looked like a falling star. A child asked for that one first.",
         "Look for a crooked star at the winter release. I make one every year.")
    ];
    // In saved resident order, for hearts 2, 3 and 5 through 10.
    static readonly string[][] Chapters=[
        [ // Lucy
            "Vas still checks my price tags. I make him read them out loud.",
            "That jam was so sharp it made my eyes water. I ate every spoonful.",
            "I’ve started weighing the windfalls separately. Nobody wants a bruised plum till they taste one.",
            "I took six little jars to market. Three people brought warm bread.",
            "We had breakfast behind the stall. I nearly forgot to open.",
            "There’s a blank tag in my apron. I want to put a name to that jam.",
            "What about First Mistake? You’re allowed to laugh. Vas nearly fell off his stool.",
            "I saved you jar number one. The price tag says one breakfast together."
        ],
        [ // Vas
            "The carver asked for payment in tea. I thought I’d come out ahead.",
            "Three pots a day for a whole month! I’ve never seen anyone drink so much tea.",
            "Sometimes I hear a knock just as I set that kettle down.",
            "I still lay out two cups by habit. My regular moved across the water last spring.",
            "A parcel came on the ferry. Plum shavings, with a little cup tucked inside.",
            "I’m sending back a tin of the tea we used to drink in winter.",
            "Would you taste this pot first? You tell me when I’ve let it sit too long.",
            "Keep that little cup here. It feels good to have a regular at this end of the counter again."
        ],
        [ // Lee
            "I rang all six bells for Justin. Every gull on the roof took off.",
            "I melted five of them down. The sixth sits under my bench.",
            "You can hear the difference if you close your eyes. Here, try the little one.",
            "I’ve been filing its lip a hair at a time after closing.",
            "Yesterday it answered the ferry. Two notes a whole river apart.",
            "I thought the forge was too loud for me to miss a sound. Then the ferry went in for repairs.",
            "Justin’s back on the water tomorrow. Want to help me test something at dawn?",
            "He rang twice when we answered. I’m leaving the little bell by the door for you."
        ],
        [ // Clover
            "One cutting grew sideways out of the pot. Kora calls it the escape artist.",
            "The others smell like spearmint. That one smells of apples after rain.",
            "I’ve given the escape artist a box all to itself. For now.",
            "Guess what’s poking up between the boards of the next box.",
            "I was cross at first. Then I saw how many bees had found it.",
            "I’m leaving a strip of mint along the far wall for them.",
            "Stand there a moment. You can hear that whole wall buzzing.",
            "I put your initials on the first cutting from our little bee garden. Mind the roots."
        ],
        [ // Anna
            "The tide chart on that map was twenty years old. I made her promise to check it first.",
            "She came back with a better chart and showed me how to read the shallows.",
            "I used to dread the sound of running feet outside the clinic.",
            "Now half the time it’s someone bringing the catch before the ice melts.",
            "I drew a proper hand on a scrap of sailcloth for the new trainees.",
            "Every one of them wraps the thumb too tight. I did too.",
            "Give me your hand a second. I want to show you how to check the knot.",
            "If I ever hurt this wrist, I know whose hands I’d trust to wrap it."
        ],
        [ // Cherry
            "I dried that boot on a post. Someone put a flower in it.",
            "It’s still there. Justin waters it when he thinks nobody’s looking.",
            "A second boot washed up. Wrong foot, wrong size. Perfect.",
            "I filled it with soil from behind the cottage.",
            "The little shoots survived the spray. I wish my fishing line lasted as well.",
            "I’m thinking of running a contest for the strangest catch.",
            "I’ve already got a prize. Two fine boots, both left feet.",
            "I want you beside me when we judge it. I’m far too fond of anything with laces."
        ],
        [ // Chesa
            "I put a dry towel by the door. She took it straight to the puddle.",
            "She was making a bed for a pup under the ramp. I felt such a fool.",
            "The pup has both ears standing up now. Well, most mornings.",
            "I took the pair of them down to the river. They refused to get their feet wet.",
            "There must be something special about sawmill mud.",
            "The mill crew put up a little sign. Mind the splash.",
            "She waits by the door a little longer these days. I think she listens for you.",
            "Bring your oldest shoes tomorrow. I’d like the three of us to walk you home."
        ],
        [ // Fiona
            "The handle on the blue tray sits just right under my thumb.",
            "I know which piece came from which cup. I can even find the crack I made first.",
            "Last week a guest broke a saucer and looked ready to cry.",
            "I brought out the blue tray. You should’ve seen her turn it over.",
            "She sent me a parcel of chipped porcelain. Enough for a whole table.",
            "Vas found a little round table with one short leg.",
            "I’ve laid the pieces out like a river. There’s a gap where the bridge should go.",
            "I kept the last blue shard for you. Will you put the bridge in?"
        ],
        [ // Justin
            "Father cut a second mark the year I could see over the rail.",
            "I found it under five coats of paint. He’d put the date beside it.",
            "I started taking the ferry out alone before I could grow a decent beard.",
            "I’d practise docking at dawn. The ducks were terrible critics.",
            "A little girl stood on a crate to wave at me today.",
            "I nearly missed the landing because I was waving back.",
            "I’ve fixed a low window into the gate. Little ones can see the water now.",
            "Come aboard before the first crossing. There’s a view from that window I want to share with you."
        ],
        [ // Kira
            "Clover swears the trick is to bruise each leaf just once.",
            "I tried counting the leaves. She caught me and tipped the whole lot in.",
            "I’m trying a cold brew in a blue jar. Give it till morning.",
            "Too thin. I’m going to leave the next one under the eaves overnight.",
            "That did it. You can taste the orchard all the way to the bottom.",
            "I bottled a few for the market. I’m nervous about putting my name on them.",
            "You can be honest with me. Would you order a second glass?",
            "I put two names on the label. Clover made the first pot worth drinking, and you gave me the nerve to sell it."
        ],
        [ // Kora
            "I punched holes in the lid for air. That’s why my bag always had crumbs in it.",
            "Clover lined the tin with moss. I still use it for the smallest starts.",
            "One of those little seedlings has reached the glasshouse roof.",
            "I’ve had to guide the branches along a wire above the door.",
            "It flowered this morning. Just one white blossom, right over the latch.",
            "I’ve been checking it every morning before I even put the kettle on.",
            "There’s a tiny green fruit now. I’ve been waiting all day to tell you.",
            "When it ripens, bring a knife. I want to share the very first slice with you."
        ],
        [ // Laura
            "The second suggestion was a roof over that bench. It was raining at the time.",
            "The third was a second bench facing it. That one made me smile.",
            "I used to take every silence in the hall as a vote against me.",
            "Outside, people can sit quietly until the words come.",
            "Someone left a drawing in my notebook. A ramp up to the benches.",
            "We measured the slope yesterday. There’s room if we move the planter.",
            "Will you sit through the next meeting with me? I speak more slowly when you’re there.",
            "I left my chair at the head of the hall empty today. The best seat in town is beside you on that bench."
        ],
        [ // Lex
            "The scarf was no wider than my little finger. Even the ends had tassels.",
            "I made the next bird a little plumper. I worried it might look cold.",
            "This year the scarf had a tiny bell sewn into the end.",
            "I heard it jingling before I saw the bird. That gave me an idea.",
            "I carved a hollow body and slipped a wooden bead inside.",
            "Give it a shake. It sounds just like a seed pod in autumn.",
            "I’m carving a pair this time. One for the mystery knitter.",
            "The other one’s yours. I picked a piece of cedar with a knot right where the heart should be."
        ],
        [ // Luna
            "Ren sketched every chamber on the back of a receipt.",
            "That little spiral once held a creature smaller than my thumbnail.",
            "I went back under the ferry with a lamp and a sieve.",
            "There’s a whole seam of them beneath the old landing.",
            "I took just one flake. You can see where two spirals overlap.",
            "I used to think being first to find a place was the best part of diving.",
            "Now I keep thinking how much I want someone else to see it.",
            "I’ve marked the shallow way in for you. At low tide we can see the whole seam together."
        ],
        [ // Ren
            "A woman came in to complain that her clock was finally on time.",
            "She liked those seven minutes. They gave her an excuse to finish her tea.",
            "I’ve begun keeping a little book of the noises people miss.",
            "A soft tick. A heavy chime. One fellow wanted his old squeak back.",
            "I found the squeak in a hinge. He grinned as soon as I opened the case.",
            "I wonder which sound you’d notice first if this shop went quiet.",
            "I’m closing early tomorrow. I want to hear the bell from the river for once.",
            "I’ve set aside seven minutes every afternoon. No repairs, no appointments. Come sit with me."
        ],
        [ // Sophie
            "I tried to straighten that star with a wet brush. The paper buckled.",
            "My sister turned the frame sideways and there it was, a whole sky in motion.",
            "I’ve started cutting the stars from old practice sheets.",
            "Hold one up to the light. You can see the brush strokes inside.",
            "Someone recognised their first attempt at writing their name.",
            "Now people bring me scraps they can’t quite bear to throw away.",
            "There’s room for one more star on my lantern. What would you like to put inside it?",
            "I left that last star loose. Each year we can slip a new wish inside together."
        ]
    ];
    // Only the successful interaction records a topic. Reading a line earns nothing.
    void Remember(Resident p,int topic){
        var previous=History.Find(m=>m.Person==p.Id && m.Topic==topic);
        if(previous!=null){
            if(previous.Day==Day)return;
            History.Remove(previous);
        }
        History.Add(new(p.Id,Day,topic,Math.Min(999,(previous?.Times??0)+1)));
        Told[p.Id]=0;
    }
    static readonly string[] Keepsakes=[
        "I tucked a petal under the price tag on my first jar of jam.",
        "I brought out my good kettle the next time we had company.",
        "I went back to the forge humming that old ferry bell’s note.",
        "I took the long way home, past the mint.",
        "I marked the day on the back of an old map.",
        "I nearly told Justin. He’d have brought up that boot again.",
        "I could have sworn I heard little paws behind us.",
        "I put my blue tray out that evening.",
        "I stayed on the pier till the last ferry came in.",
        "I tried a little extra mint in the next pot.",
        "I was still smiling when I watered the seedlings.",
        "I sat on the bench outside the hall for a while afterwards.",
        "I found a quiet corner to work in after that.",
        "I caught myself humming on the way home.",
        "I wanted the afternoon to last a little longer.",
        "I folded a paper star to remember it by."
    ];
    string Recall(Memory m,int variation){
        string when=m.Day==Day?"today":m.Day==Day-1?"yesterday":$"on day {m.Day}";
        string what=m.Topic switch{
            0=>"you brought me flowers",1=>"you gave me a cedar bird",2=>"you helped with my shift",
            3=>"we went fishing",4=>"we sat down for tea",_=>"we explored Glowpool"};
        if(variation==0 && m.Times>1)return $"That’s {m.Times} times now. I remember when {what} {when}.";
        if(variation==0)return $"I keep thinking about how {what} {when}.";
        if(variation==1)return $"Remember when {what}? "+Keepsakes[m.Person];
        return m.Topic switch{
            0=>"I’d like to see where those flowers grow. Would you show me sometime?",
            1=>"The grain on that little bird looks like feathers when the light catches it.",
            2=>"I used to rush through that job. It went so much better with two of us.",
            3=>"Next time we fish together, let’s get there before the pier gets busy.",
            4=>"I could do with another afternoon like that. Tea and a seat across from you.",
            _=>"Which part of Glowpool would you go back to first?"};
    }
    internal string Story(Resident p){
        if(Near()!=p)return "Let’s talk when you’re closer.";
        ChatWith(p);
        var memories=History.Where(m=>m.Person==p.Id).Reverse().ToArray();
        if(memories.Length>0){
            int turn=Told[p.Id];
            Told[p.Id]=turn>=1000000?0:turn+1;
            // Keep every friendship chapter available between conversations.
            if(turn%4!=0){
                int n=turn-1-turn/4;
                return Recall(memories[n%memories.Length],n/memories.Length%3);
            }
        }
        return FriendshipStory(p.Id,p.Hearts);
    }
    internal static string FriendshipStory(int id,int hearts){
        var lines=Stories[id];
        return hearts switch{
            0=>lines.beginning,1=>lines.later,4=>lines.close,
            2 or 3=>Chapters[id][hearts-2],
            _=>Chapters[id][hearts-3]
        };
    }
    internal string Calendar(){
        string Night(int d)=>d%2==0?"River fireworks":Festivals[d/2%4];
        int first=Day+(Time>=695?1:0);
        var plan=Booked>=0 && Time<490?$"   ·   {Names[Booked]} — {Plan}":"";
        return "19:00    "+string.Join("    /    ",Enumerable.Range(first,4).Select(d=>$"Day {d}   {Night(d)}"))+plan;
    }
    internal bool MineOffer(Resident p)=>CanJoin(p) && Time is >=100 and <=340 && Depth!=0 && Roads.Safe(0);
}
