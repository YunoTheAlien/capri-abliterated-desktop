namespace BlockPlacer.Gameplay;

// Facts committed by one explorer. Request is the active input when the
// effect happened. Several held inputs may have contributed to the work.
public enum PlayerEffectKind { Placed, Harvested, PickedUp }
public readonly record struct PlayerEffect(long Sequence,long Request,PlayerEffectKind Kind,Cell At,Tile Item,int Count);

// Opt-in, local process only. Never call an observer on the simulation thread.
// Falling behind ends this observation window instead of hiding a gap.
public sealed class PlayerEffects : IDisposable
{
    const int Limit=32;
    readonly Queue<PlayerEffect> pending=new(Limit);
    readonly long first;
    long sequence;
    bool closed;
    public int Seat {get;}
    internal PlayerEffects(int seat,long firstRequest){Seat=seat;first=firstRequest;}
    public bool Active { get { lock(pending)return !closed; } }

    internal void Record(long request,PlayerEffectKind kind,Cell at,Tile item,int count){
        if(request<first)return; // No work already held when the watch started.
        lock(pending){
            if(closed)return;
            if(pending.Count==Limit){Close();return;}
            pending.Enqueue(new(++sequence,request,kind,at,item,count));
        }
    }
    public bool TryRead(out PlayerEffect effect){
        lock(pending)return pending.TryDequeue(out effect);
    }
    void Close(){closed=true;pending.Clear();}
    public void Dispose(){lock(pending)Close();}
}

public sealed partial class ExplorerState
{
    // Bound for the duration of one server operation under the room lock.
    // No callback, public member or checkpoint field on the saved player.
    PlayerEffects? recording;
    long recordingRequest;
    internal readonly struct Recording(ExplorerState player) : IDisposable
    {
        public void Dispose(){player.recording=null;player.recordingRequest=0;}
    }
    internal Recording During(PlayerEffects? effects,long request){
        recording=effects;recordingRequest=request;
        return new(this);
    }
    internal void Committed(PlayerEffectKind kind,Cell at,Tile item,int count=1)=>
        recording?.Record(recordingRequest,kind,at,item,count);
}

public sealed partial class StockRoom
{
    internal PlayerEffects? Watch(int seat,PlayReply latest,object connection){
        lock(gate){
            var cursor=seats[seat];
            if(latest.Room!=id || latest.Next!=cursor.Next || !cursor.Active || cursor.Input is not {} input ||
                input.Connection!=connection)return null;
            input.Effects?.Dispose();
            return input.Effects=new(seat,cursor.Next);
        }
    }
}

public sealed partial class RiversideHost
{
    internal PlayerEffects? Watch(RiversideInvite invite,PlayReply latest,object connection){
        // Only an original in-process invitation from this host. No address,
        // copied code, remote peer or client-supplied seat can open a feed.
        int seat=Array.IndexOf(invites,invite);
        return seat<0 || stop.IsCancellationRequested?null:room.Watch(seat,latest,connection);
    }
}
