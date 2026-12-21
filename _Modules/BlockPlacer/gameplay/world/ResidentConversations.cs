using System.Numerics;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // One live conversation per connection. Keep the actual worker and post
    // references so a rehired resident cannot inherit a pending reply.
    sealed record Conversation(Tenant Person,VillageLot? Home,Settlement? Town,TalkingSpot? Spot);
    internal sealed record TalkingSpot(Cell Cell,Vector3? OnRoute,double Angle);
    readonly Conversation?[] conversations=new Conversation?[2];

    internal void BeginTalk(int seat,Neighbourhood.Candidate peer,ExplorerState player){
        TalkingSpot? spot=null;
        // An outing, table reservation or call already owns the route. Keep
        // those scripts running. Ordinary shifts still produce and deliver.
        if(peer.Home is {} lot && (peer.Person.Call==null || peer.Person.Call.Evening!=null) && Visiting(lot,peer.Person)==null &&
            !TrainingGuard(lot,peer.Person)){
            var face=player.Feet-peer.Centre;
            spot=new(peer.Cell,peer.VisitCentre??peer.Delivery,Math.Atan2(face.X,face.Z)*180/Math.PI);
        }
        conversations[seat]=new(peer.Person,peer.Home,peer.Town,spot);
    }
    internal void EndTalk(int seat)=>conversations[seat]=null;
    internal bool TalkingTo(int seat,Neighbourhood.Candidate peer)=>conversations[seat] is {} talk &&
        ReferenceEquals(talk.Person,peer.Person) && talk.Home==peer.Home && talk.Town==peer.Town;
    internal TalkingSpot? TalkAt(VillageLot home,Tenant worker){
        foreach(var talk in conversations)
            if(talk?.Home==home && ReferenceEquals(talk.Person,worker) && talk.Spot!=null &&
                (worker.Call==null || worker.Call.Evening!=null) && !Sheltering(home) && Visiting(home,worker)==null)return talk.Spot;
        return null;
    }
    // Called after scanning the current world, including any edits from
    // the other player. Never keep a remote or obstructed speaker selected.
    internal void CheckTalk(int seat,ExplorerState player,IReadOnlyList<Neighbourhood.Candidate> nearby){
        if(conversations[seat]==null)return;
        for(int i=0;i<nearby.Count;i++){
            var peer=nearby[i];
            if(TalkingTo(seat,peer) && Neighbourhood.Available(this,peer.Person,peer.Centre,peer.Home,peer.Town,seat) &&
                BesideSpeaker(player,peer))return;
        }
        EndTalk(seat);
    }
}
