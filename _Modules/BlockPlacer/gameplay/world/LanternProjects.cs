using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public enum LanternStage { Paper,Frame,Choose,Ready,Lit,Finished }
public enum LanternLimit { None,Full,Fed }
public enum LanternScene { Introduction,Invite,Help,Pattern,Waiting,Cuttings,Thanks,Quiet,Display,Done,Deliver,Shared }
public sealed record LanternTalk(Guid Who,int Artist,long Day,LanternScene Scene,int Other=-1,Guid? Maker=null,
    int Pattern=0,int Answer=-1,int Chats=0,string? HelperTown=null,Tile Material=Air,Cell? Store=null,
    LanternLimit Limit=LanternLimit.None){
    public bool CanAnswer()=>Answer==-1 && Scene is LanternScene.Invite or LanternScene.Help or LanternScene.Pattern
        or LanternScene.Waiting or LanternScene.Cuttings or LanternScene.Thanks or LanternScene.Deliver;
    public bool Valid()=>Who!=Guid.Empty && Artist is >=0 and <16 && Day>=0 && Enum.IsDefined(Scene) &&
        Other is >=-1 and <16 && Pattern is 0 or 1 && Answer is >=-1 and <=1 && Chats is >=0 and <=5 &&
        (Scene is not (LanternScene.Help or LanternScene.Deliver) || Other>=0 && Maker.HasValue && Maker!=Guid.Empty) &&
        (Limit==LanternLimit.None || Scene==LanternScene.Thanks && Material==Air && Enum.IsDefined(Limit) ||
            Scene==LanternScene.Cuttings && Limit==LanternLimit.Full && Answer!=1) &&
        (Store==null || Scene==LanternScene.Thanks && Material!=Air && Valley.Inside(Store.Value)) &&
        (Material==Air || Scene switch{
            LanternScene.Invite=>Material is BarkPaper or LanternShade,
            LanternScene.Help=>Material==LanternFrame,
            LanternScene.Deliver=>Material==LanternDesign.Note(Other) && LanternDesign.AddressedTo(Material,Artist),
            LanternScene.Thanks=>Material==LanternDesign.For(Artist).Gift,
            _=>false});
}

public sealed record LanternWork(LanternStage Stage=LanternStage.Paper,long Since=0,int Pattern=0,LanternTalk? Last=null,
    Tile Offcut=Air,int Courier=-1,int AnswerBy=-1){
    public bool Valid(Tenant owner)=>owner.Named && Enum.IsDefined(Stage) && Since>=0 && Pattern is 0 or 1 &&
        AnswerBy is >=-1 and <=1 && Courier is >=-1 and <=1 && (Offcut==Air || Offcut==PaperCutting && Courier<0) &&
        (Offcut==Air && Courier<0 || Stage is LanternStage.Ready or LanternStage.Lit or LanternStage.Finished) &&
        (Last==null || Last.Valid() && Last.Who==owner.Identity && Last.Artist==owner.Look%16 && Last.Answer>=0);
}

public sealed record LanternDesign(string Helper,string First,string Second,string Story,Tile Gift,string Origin,int Chats=2){
    public string Shape(int pattern)=>pattern==0?First:Second;
    // A letter keeps its sender even when banked, dropped or traded.
    public static Tile Note(int artist)=>artist is >=0 and <16?(Tile)((int)AnnaNote+artist):Air;
    public static bool AddressedTo(Tile note,int look)=>note is >=AnnaNote and <=VasNote &&
        For(note-AnnaNote).Helper==Valley.TownNames[look%16];
    // Neoni Town DiveChats.Lanterns in Riverside character order. The helper
    // always belongs to the maker, even when a different player lends a hand.
    public static LanternDesign For(int artist)=>Valley.TownNames[artist%16] switch{
        "Anna"=>new("Laura","crescent","comet","My night patients miss seeing the sky.",VegetableSoup,"A warm bowl helps after a late night.",5),
        "Cherry"=>new("Luna","silver fin","curling wave","Dad drew little fish on the tide charts for me.",Bread,"You’ll want something for the walk back."),
        "Chesa"=>new("Lex","fox tail","paw print","On my first night run I followed a fox home.",Bark,"That bark folds nicely round a trail map."),
        "Clover"=>new("Kora","marigold","daisy","I found my old seed book pressed full of petals.",Berries,"Berries always remind me of the garden.",5),
        "Fiona"=>new("Laura","treble clef","little drum","I still have the ticket from my first show.",VegetableSoup,"Soup’s good for the voice after a show."),
        "Justin"=>new("Cherry","anchor","sail","We used to guide the last ferry in by hand.",Planks,"Every boat starts with one good board."),
        "Kira"=>new("Sophie","swallow","long ribbon","My first kite came apart above the river.",WoodGear,"That gear would turn a lovely kite reel."),
        "Kora"=>new("Kira","honeycomb","bee wing","Every winter I miss the bees in the window box.",Seeds,"A little sun and these seeds will do well."),
        "Laura"=>new("Fiona","radio tower","sound wave","The first time I went on air only one person called.",IronGear,"A gear like this turns my tuning dial."),
        "Lee"=>new("Ren","spark","star","My first forge had a hole in its roof. Best view in town.",IronIngot,"A good bar rings when you tap it.",5),
        "Lex"=>new("Justin","oak leaf","little boat","I carved my initials in the first boat we built.",Planks,"I’d use this board for a little boat."),
        "Lucy"=>new("Kora","apple blossom","pear leaf","Mum wrapped our first sale in flower paper.",Seeds,"Mum always said to save a few seeds.",5),
        "Luna"=>new("Justin","sea fan","starfish","There is a whole garden under the ferry landing.",Pebble,"I like a stone that fits the palm."),
        "Ren"=>new("Lex","brass cog","clock hand","The clock used to strike thirteen on my birthday.",IronGear,"One small gear can wake a whole clock."),
        "Sophie"=>new("Kira","moth","butterfly","My sister taught me to fold light into paper.",DecorLantern,"I love a little light by the window."),
        _=>new("Cherry","steam spiral","rising sun","We used to brew tea by the docks at dawn.",Bread,"Bread goes well with morning tea.",5)
    };
}

public sealed partial class Valley
{
    IEnumerable<Tenant> Makers(Settlement town)=>Neighbours(town).Where(t=>t.Named);
    public LanternTalk? LanternQuestion(VillageLot? lot,Tenant person,ExplorerState[] players,int seat){
        if(!CanTalk(lot,person,seat) || seat>=players.Length || person.Call is {} call && call.Elapsed<call.Travel)return null;
        var home=SocialVenue(lot,person);
        if(home==null || home.Phase!=BuildPhase.Open || Sheltering(home))return null;
        if((lot==null?BetweenJobs(VillageOf(home),person):WorkerAt(lot,person)) is not {} spot)return null;
        if(Warded(spot,2,person.Look+1) || !BesideOuting(players[seat],spot))return null;
        int artist=person.Look%16;
        var design=LanternDesign.For(artist);
        var work=person.Lantern??new();
        var bag=players[seat].Bag;
        LanternTalk Cue(LanternScene scene){
            var talk=new LanternTalk(person.Identity,artist,MarketDay,scene,Pattern:work.Pattern);
            if(scene==LanternScene.Invite)return talk with{Material=bag.GetValueOrDefault(LanternShade)>0
                ?LanternShade:bag.GetValueOrDefault(BarkPaper)>0?BarkPaper:Air};
            if(scene==LanternScene.Help && bag.GetValueOrDefault(LanternFrame)>0)return talk with{Material=LanternFrame};
            if(scene==LanternScene.Cuttings && bag.GetValueOrDefault(LanternDesign.Note(artist))>=100000000)
                return talk with{Limit=LanternLimit.Full};
            if(scene!=LanternScene.Thanks)return talk;
            var gift=design.Gift;
            if(ExplorerState.Nourishment(gift)>0 && !players[seat].Hungry)return talk with{Limit=LanternLimit.Fed};
            if(bag.GetValueOrDefault(gift)>=100000000)return talk with{Limit=LanternLimit.Full};
            if(person.Belongings?.GetValueOrDefault(gift)>0)return talk with{Material=gift};
            // Leave a spare after the town's existing construction, kitchen,
            // field and market claims. The manager controls shared bread.
            if(!Warded(home.Store) && Contents(home.Store) is {} bin && Spare(home,gift,bin)>1 &&
                (gift!=Bread || home.ShareBread))return talk with{Material=gift,Store=home.Store};
            return talk;
        }
        // The cast is unique across the world. The player can carry a
        // request to another village, but must speak to the helper there.
        var people=SettledArtists().ToArray();
        bool Apart(string name)=>people.Any(t=>TownNames[t.Look%16]==name && !person.CanSocialiseWith(t));
        if(work.Last is {} last && last.Day==MarketDay){
            if(last.Scene is LanternScene.Help or LanternScene.Deliver && !people.Any(t=>t.Identity==last.Maker && person.CanSocialiseWith(t)) ||
                last.Scene is LanternScene.Invite or LanternScene.Waiting or LanternScene.Cuttings && Apart(design.Helper))
                return Cue(LanternScene.Quiet);
            return work.AnswerBy<0 || work.AnswerBy==seat?last:Cue(LanternScene.Shared);
        }
        if(work.Stage==LanternStage.Lit && MarketDay>work.Since)return Cue(LanternScene.Thanks);
        if(work.Stage==LanternStage.Choose)return Cue(LanternScene.Pattern);
        // Only the explorer who took the folded note can deliver it. Neither
        // a remembered choice nor a pending errand is a second item.
        foreach(var sender in people){
            if(sender.Lantern?.Courier!=seat || !sender.CanSocialiseWith(person))continue;
            var note=LanternDesign.Note(sender.Look%16);
            if(LanternDesign.AddressedTo(note,artist) && CanHandOver(person,players[seat],note))
                return Cue(LanternScene.Deliver) with{Other=sender.Look%16,Maker=sender.Identity,Material=note};
        }
        var maker=people.Where(t=>t.Lantern?.Stage==LanternStage.Frame && person.CanSocialiseWith(t) &&
            LanternDesign.For(t.Look).Helper==TownNames[artist]).OrderBy(t=>t.Lantern!.Since).ThenBy(t=>t.Look%16).FirstOrDefault();
        if(maker!=null)return Cue(LanternScene.Help) with{Other=maker.Look%16,Maker=maker.Identity};
        if(work.Offcut==PaperCutting && !Apart(design.Helper))return Cue(LanternScene.Cuttings);
        if(work.Stage==LanternStage.Finished)return Cue(LanternScene.Done);
        if(work.Stage==LanternStage.Paper && person.Conversations<design.Chats)
            return Cue(LanternScene.Introduction) with{Chats=design.Chats-person.Conversations};
        if(Apart(design.Helper))return Cue(LanternScene.Quiet);
        if(work.Stage is LanternStage.Paper or LanternStage.Frame){
            var helper=people.FirstOrDefault(t=>TownNames[t.Look%16]==design.Helper);
            var place=helper==null?null:lots.FirstOrDefault(l=>l.Staff.Contains(helper)) is {} post
                ?VillageOf(post):Villages.FirstOrDefault(v=>v.Available.Contains(helper));
            return Cue(work.Stage==LanternStage.Paper?LanternScene.Invite:LanternScene.Waiting) with{HelperTown=place?.Name};
        }
        return Cue(LanternScene.Display);
    }

    public bool AnswerLantern(VillageLot? lot,Tenant person,ExplorerState[] players,int seat,LanternTalk quote,int choice){
        if(choice is not (0 or 1) || !quote.CanAnswer() || LanternQuestion(lot,person,players,seat)!=quote)return false;
        var work=person.Lantern??new();
        switch(quote.Scene){
            case LanternScene.Invite when choice==0:
                if(quote.Material is not (BarkPaper or LanternShade))return false;
                players[seat].Spend(quote.Material);
                work=work with{Stage=LanternStage.Frame,Since=MarketDay};break;
            case LanternScene.Help when choice==0:
                if(quote.Material!=LanternFrame)return false;
                var maker=SettledArtists().First(t=>t.Identity==quote.Maker);
                players[seat].Spend(quote.Material);
                maker.Lantern=maker.Lantern! with{Stage=LanternStage.Choose};break;
            case LanternScene.Pattern:
                work=work with{Stage=LanternStage.Ready,Pattern=choice,Offcut=PaperCutting};break;
            case LanternScene.Cuttings:
                if(work.Offcut!=PaperCutting)return false;
                if(choice==0){
                    if(!Credit(person.Belongings??=[],PaperBookmark,1))return false;
                }else{
                    var note=LanternDesign.Note(quote.Artist);
                    if(players[seat].Bag.GetValueOrDefault(note)>=100000000)return false;
                    players[seat].Give(note);
                }
                work=work with{Offcut=Air,Courier=choice==1?seat:-1};break;
            case LanternScene.Deliver when choice==0:
                if(!CanHandOver(person,players[seat],quote.Material))return false;
                var sender=SettledArtists().First(t=>t.Identity==quote.Maker);
                HandOver(person,players[seat],quote.Material);
                sender.Lantern=sender.Lantern! with{Courier=-1};break;
            case LanternScene.Thanks:
                if(choice==0){
                    var gift=LanternDesign.For(quote.Artist).Gift;
                    if(quote.Material!=gift || players[seat].Bag.GetValueOrDefault(gift)>=100000000)return false;
                    var source=quote.Store is {} at?Contents(at):person.Belongings;
                    if(source==null || source.GetValueOrDefault(gift)<1)return false;
                    Debit(source,gift,1);
                    players[seat].Give(gift);
                }
                work=work with{Stage=LanternStage.Finished};break;
        }
        person.Lantern=work with{Last=quote with{Answer=choice},AnswerBy=seat};
        return true;
    }

    IEnumerable<Tenant> SettledArtists()=>lots.Where(l=>l.Phase==BuildPhase.Open).SelectMany(l=>l.Staff)
        .Concat(Villages.SelectMany(v=>v.Available)).Where(t=>t.Named);

    void LightProjects(Settlement town,LanternNight night){
        int spaces=MarketLights.Hooks.Count(hook=>Block(night.Front+hook)==Air)-1;
        var ready=Makers(town).Where(t=>t.Lantern?.Stage==LanternStage.Ready).OrderBy(t=>t.Lantern!.Since)
            .ThenBy(t=>t.Look%16).Take(Math.Min(16,spaces)).ToArray();
        night.Designs=ready.Select(t=>(byte)(2*(t.Look%16)+t.Lantern!.Pattern)).ToArray();
        foreach(var maker in ready)maker.Lantern=maker.Lantern! with{Stage=LanternStage.Lit,Since=MarketDay};
    }
}
