using DesktopNeon.Choices;

namespace BlockPlacer.Gameplay;

public enum SharedMoment { Table,Bread,Fishing,Star,Leaf,Trout }
public sealed record Friendship(SharedMoment First,SharedMoment Recent,long Day,int Bond);
public sealed record TownFriend(string Name,Friendship Memory);
public sealed record SocialBreak(string Task,string Friend,string Place);

public sealed partial class Valley
{
    // DiveFestival.Interests uses Town visitor order. Match by character
    // because Riverside includes the shopkeepers and orders names differently.
    [Flags] enum Interest { Paper=1,Wind=2,Trails=4,Lanterns=8,River=16 }
    static Interest Interests(Tenant person)=>!person.Named?0:TownNames[person.Look%16] switch{
        "Cherry" or "Justin" or "Luna"=>Interest.Wind|Interest.River,
        "Chesa" or "Lex"=>Interest.Wind|Interest.Trails,
        "Fiona" or "Sophie"=>Interest.Paper|Interest.Lanterns,
        "Kira"=>Interest.Paper|Interest.Wind|Interest.Lanterns,
        "Kora"=>Interest.Paper|Interest.Trails,
        "Ren"=>Interest.Trails|Interest.Lanterns,
        "Laura"=>Interest.Paper|Interest.Lanterns|Interest.River,
        _=>0
    };

    int PairScore(Settlement town,Tenant a,Tenant b,bool fishing,bool festival){
        int Recent(Tenant t)=>t.Identity==town.LastWest || t.Identity==town.LastEast?24:0;
        int shared=a.Named && b.Named?TownBackground.For(a.Look).Interests & TownBackground.For(b.Look).Interests:0;
        int match=festival?(Interests(a)&Interests(b)).HasFlag(Interest.Lanterns)?14:0:
            (shared&(fishing?2:1))!=0?14:shared!=0?6:0;
        int stress=(a.Practice?.StressAt(MarketDay)??0)+(b.Practice?.StressAt(MarketDay)??0);
        int bond=a.Friends?.GetValueOrDefault(b.Identity)?.Bond??0;
        int scatter=(int)(Profile.Hash(Math.Min(a.Look,b.Look),Math.Max(a.Look,b.Look),(int)(MarketDay+town.SharedTables),8135)*19);
        int rest=fishing && stress>=10?-stress:stress;
        return scatter+Math.Min(8,2*bond)+match+rest-Recent(a)-Recent(b);
    }

    // Keep just the best few routes to try. Screening a whole street first
    // avoids permanently skipping people who moved into the later houses.
    List<(int Left,int Right,int Score)> GuestPairs(Settlement town,Guest[] nearby,
        bool fishing,bool festival,int limit){
        var best=new List<(int Left,int Right,int Score)>(limit);
        for(int i=0;i<nearby.Length;i++)for(int j=0;j<nearby.Length;j++){
            var a=nearby[i];var b=nearby[j];
            if(a.Home.Front.X>b.Home.Front.X || !a.Person.CanSocialiseWith(b.Person) ||
                a.Job is {} first && b.Job is {} second && (!CommonTrade(first,second) || a.Home==b.Home && first!=0))continue;
            int score=PairScore(town,a.Person,b.Person,fishing,festival);
            if(best.Count==limit){
                if(best[^1].Score>=score)continue;
                best.RemoveAt(limit-1);
            }
            int index=best.Count;
            while(index>0 && best[index-1].Score<score)index--;
            best.Insert(index,(i,j,score));
        }
        // Give close matches a turn without displacing a clear favourite. Rebuild
        // from this settlement's last completed visit. A mirrored entry is one pair.
        if(best.Count>1&&best[0].Score-best[1].Score<=3){
            var seed=new Seed();
            int goal=festival?3:fishing?2:1;
            seed.Begin(goal,MarketDay);
            List<DesktopNeon.Choices.Idea> offers=[];
            for(int k=0;k<best.Count;k++){
                var pair=best[k];
                int gap=best[0].Score-pair.Score;
                if(gap>3)break;
                if(offers.Any(o=>best[o.Id-1].Left==pair.Right&&best[o.Id-1].Right==pair.Left))continue;
                var a=nearby[pair.Left].Person;
                var b=nearby[pair.Right].Person;
                bool last=a.Identity==town.LastWest&&b.Identity==town.LastEast ||
                    b.Identity==town.LastWest&&a.Identity==town.LastEast;
                offers.Add(new(k+1,4-gap,last?3:1));
                if(last)seed.Note(goal,MarketDay,1,k+1,Feedback.Used);
            }
            int draw=new Random(unchecked((int)(MarketDay*521+town.SharedTables*127+goal))).Next();
            int first=(seed.Pick(goal,MarketDay,offers,draw)?.Id??1)-1;
            if(first>0){
                var pair=best[first];
                best.RemoveAt(first);
                best.Insert(0,pair);
            }
        }
        return best;
    }

    // Only settle after both have arrived and the activity has succeeded.
    // Repeated visits can change today's story but earn just one point.
    void RememberPair(Settlement town,TableVisit visit,SharedMoment moment){
        town.LastWest=visit.West;town.LastEast=visit.East;
        var a=Neighbours(town).FirstOrDefault(t=>t.Identity==visit.West);
        var b=Neighbours(town).FirstOrDefault(t=>t.Identity==visit.East);
        if(a==null || b==null || !a.CanSocialiseWith(b))return;
        ResidentSkill? skill=moment==SharedMoment.Fishing?ResidentSkill.Fishing:null;
        Practise(a,skill,true);Practise(b,skill,true);
        if(!a.Named || !b.Named)return;
        var previous=a.Friends?.GetValueOrDefault(b.Identity)??b.Friends?.GetValueOrDefault(a.Identity);
        var memory=new Friendship(previous?.First??moment,moment,MarketDay,
            previous==null?1:Math.Min(10,previous.Bond+(previous.Day<MarketDay?1:0)));
        (a.Friends??=[])[b.Identity]=memory;
        (b.Friends??=[])[a.Identity]=memory;
    }

    public SocialBreak? FreeTime(Tenant person){
        if(HomeOf(null,person) is not {} house || Visiting(house,person) is not {} visit ||
            Lot(visit.Table) is not {} venue || BreakPartner(house,person) is not {} friend ||
            AwayFromWork(house,person) is not {} task)return null;
        return new(task,friend,VillagePlan.Names[venue.Parcel.Design]);
    }

    public TownFriend[] FriendsOf(VillageLot? lot,Tenant person){
        if(!person.Named || person.Friends is not {} friends)return [];
        var town=lot==null?Villages.FirstOrDefault(v=>v.Available.Any(t=>ReferenceEquals(t,person))):VillageOf(lot);
        if(town==null)return [];
        return Neighbours(town)
            .Where(other=>other.Named && person.CanSocialiseWith(other) && friends.ContainsKey(other.Identity))
            .Select(other=>new TownFriend(TownNames[other.Look%16],friends[other.Identity]))
            .OrderByDescending(f=>f.Memory.Day).ThenByDescending(f=>f.Memory.Bond)
            .ThenBy(f=>f.Name,StringComparer.Ordinal).ToArray();
    }
}
