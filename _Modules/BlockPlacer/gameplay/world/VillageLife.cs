namespace BlockPlacer.Gameplay;

public sealed partial class ExplorerState
{
    public Guid? Spouse {get;set;}
    public string? PartnerName {get;set;}
    public void Separate(){Spouse=null;PartnerName=null;}
}

public sealed partial class Valley
{
    public bool VisitTenant(VillageLot lot,Tenant person,int seat){
        if(seat is <0 or >1 || lot.Phase!=BuildPhase.Open || !lots.Contains(lot) ||
            !lot.Staff.Contains(person) || person.NextVisit[seat]>0 || Sheltering(lot))return false;
        person.Hearts[seat]=Math.Min(5,person.Hearts[seat]+1);person.NextVisit[seat]=60000;
        return true;
    }
    public bool Marry(VillageLot lot,Tenant person,ExplorerState[] players,int seat){
        if(seat is <0 or >1 || players.Length!=2 || players[seat].Spouse!=null || !lots.Contains(lot) ||
            !lot.Staff.Contains(person) || person.Hearts[seat]!=5 || Sheltering(lot) ||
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
        foreach(var site in lots){
            foreach(var resident in site.Staff)if(resident.Call!=null)changed|=AdvanceCall(site,resident,ms);
            if(site.Phase!=BuildPhase.Open || scheduled && !site.Awake)continue;
            foreach(var resident in site.Staff)
                for(int seat=0;seat<2;seat++)resident.NextVisit[seat]=Math.Max(0,resident.NextVisit[seat]-ms);
            if(site.Recovery>0){
                site.Recovery=Math.Max(0,site.Recovery-ms);changed|=site.Recovery==0;
            }
            if(!site.Raids)continue;
            int before=site.RaidClock;
            site.RaidClock+=Math.Min(ms,30000);
            if(site.RaidClock<300000){changed|=before<270000 && Threat(site);continue;}
            site.RaidClock-=300000;
            bool defended=!CanEnter(site.Front.X,site.Front.Z,VisitorKind.Enemy) ||
                Warded(site.Front,2) || Directory(site).Any(l=>l.Staff.Any(t=>t.Job==12 &&
                    SafeTrip(l.Front,site.Front,t.Look+1)));
            if(defended){site.Defences++;site.LastRaid="Raid repelled";}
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
