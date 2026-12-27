namespace BlockPlacer.Gameplay;

public sealed partial class ExplorerState
{
    public Guid? Spouse {get;set;}
    public string? PartnerName {get;set;}
    public void Separate(){Spouse=null;PartnerName=null;}
}

public sealed partial class Valley
{
    public bool AnswerVisit(VillageLot? lot,Tenant person,ExplorerState[] players,int seat,TownReply reply,out Tile received){
        received=Tile.Air;
        if((uint)seat>=players.Length || !person.Named)return false;
        bool date=CanDate(person,players,seat);
        if(!(date?reply is TownReply.Date or TownReply.Friends:reply is TownReply.Accept or TownReply.Talk) ||
            !VisitTenant(lot,person,seat,reply))return false;
        if(reply==TownReply.Date){
            person.Dates[seat]=Math.Min(5,person.Dates[seat]+1);
            var item=person.Keepsake;
            if(item!=Tile.Air && players[seat].Bag.GetValueOrDefault(item)<100000000){
                players[seat].Give(item);
                person.Keepsake=Tile.Air;
                received=item;
            }
        }
        return true;
    }

    public bool VisitTenant(VillageLot? lot,Tenant person,int seat,TownReply reply=TownReply.None){
        if(!CanVisit(lot,person,seat) || person.NextVisit[seat]>0 || !Enum.IsDefined(reply) || reply==TownReply.Daily)return false;
        RecordVisit(person,seat,reply);
        return true;
    }
    void RecordVisit(Tenant person,int seat,TownReply reply){
        person.Replies[seat]=reply;
        if(person.Named && reply!=TownReply.None){
            person.ChatDay[seat]=MarketDay;
            person.Conversations=Math.Min(5,person.Conversations+1);
        }
        person.GainHeart(seat);person.NextVisit[seat]=60000;
    }
    public bool Marry(VillageLot? lot,Tenant person,ExplorerState[] players,int seat){
        if(!CanVisit(lot,person,seat) || players.Length!=2 || players[seat].Spouse!=null || person.Hearts[seat]<Tenant.ProposalHearts ||
            players.Any(p=>p.Spouse==person.Identity))return false;
        players[seat].Spouse=person.Identity;players[seat].PartnerName=person.Name;return true;
    }
    public static bool Threat(VillageLot site)=>site.Raids && site.Phase==BuildPhase.Open && site.RaidClock>=270000;
    public static bool Sheltering(VillageLot site)=>Threat(site) || site.Recovery>0;
    public static Cell RaiderAt(VillageLot site)=>site.Front+new Cell(0,0,Math.Max(1,(300000-site.RaidClock)/2000));
    public void SetRaids(VillageLot lot,bool enabled){
        if(!lots.Contains(lot) || lot.Phase!=BuildPhase.Open)return;
        lot.Raids=enabled;lot.RaidClock=enabled?270000:0;
    }
    // A raid advances only in live time. Never penalise a player for a long
    // absence. Only work time is at risk. No mutation of buildings or stock.
    bool VillageLife(int ms){
        bool changed=false;
        void Cooldown(Tenant resident){
            for(int seat=0;seat<2;seat++)resident.NextVisit[seat]=Math.Max(0,resident.NextVisit[seat]-ms);
        }
        foreach(var village in Villages){
            if(village.NextArrivalDay<=MarketDay && UntilDusk>0)changed|=Welcome(village);
            foreach(var resident in village.Available)Cooldown(resident);
        }
        foreach(var site in lots){
            foreach(var resident in site.Staff)if(resident.Call is {Trip:null,Evening:null})changed|=AdvanceCall(site,resident,ms);
            if(site.Phase!=BuildPhase.Open || scheduled && !site.Awake)continue;
            foreach(var resident in site.Staff)Cooldown(resident);
            if(site.Recovery>0){
                site.Recovery=Math.Max(0,site.Recovery-ms);changed|=site.Recovery==0;
            }
            if(!site.Raids)continue;
            int before=site.RaidClock;
            site.RaidClock+=Math.Min(ms,30000);
            if(site.RaidClock<300000){changed|=before<270000 && Threat(site);continue;}
            site.RaidClock-=300000;
            bool defended=!CanEnter(site.Front.X,site.Front.Z,VisitorKind.Enemy) ||
                Warded(site.Front,2) || Members(VillageOf(site)).Any(l=>l.Admits(VisitorKind.Resident) &&
                    l.Staff.Any(t=>t.Job==12 && InRange(l.Front,site.Front,t.GuardRange) &&
                    SafeTrip(l.Front,site.Front,t.Look+1)));
            if(!defended && DefendWithPet(site) is {} pet){
                site.Defences++;site.LastRaid=pet.Name+" repelled the raid";
            }else if(defended){site.Defences++;site.LastRaid="Raid repelled";}
            else{
                // Recovery is shared. Average the protection of the workers at this address.
                int protection=site.Staff.Count==0?0:site.Staff.Sum(t=>t.Protection)/site.Staff.Count;
                site.Recovery=30000-protection*1000;site.LastRaid="Raid interrupted work";
            }
            changed=true;
        }
        return TableTime(ms) | changed;
    }
}
