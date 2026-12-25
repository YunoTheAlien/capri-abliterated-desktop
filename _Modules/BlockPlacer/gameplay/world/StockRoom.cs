using System.Text.Json;
using System.Text.Json.Serialization;
using static BlockPlacer.Gameplay.MessageFrames;

namespace BlockPlacer.Gameplay;

public enum StockAction { Inspect,Take,TakeStack,Store,StoreStack }
public enum StockResult { Viewed,Moved,Blocked,Invalid,WrongRoom,OutOfOrder }
public sealed record StockHello(Guid Room,long Next);
public sealed record StockRequest(Guid Room,long Number,StockAction Action,Cell At,Tile Item);

// Only the server owns the recursive assembly and the order of fitted stacks.
// These are display values for the first item, never input for a later move.
public sealed record StockFace(int Count,Tile[] Parts,int Water,ToolStats? Tool);
public sealed record StockReply(long Number,StockResult Result,StockFace? Pack=null,StockFace? Store=null);

public sealed partial class StockRoom(Expedition world,int explorerHealth=10,int neonHealth=10)
{
    sealed class Cursor{
        public bool Active;
        public Controls? Input;
        public PlayRequest? LastPlay;
        public PlayResult? Outcome;
        public StockRequest? Last;
        public StockReply? Result;
        public long Next=1;
    }
    readonly Guid id=Guid.NewGuid();
    readonly Cursor[] seats=[new(),new()];
    readonly object gate=new();
    static readonly JsonSerializerOptions strict=new(){
        RespectRequiredConstructorParameters=true,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties=false,MaxDepth=6
    };

    // The host assigns the seat on a trusted stream. Give this room exclusive
    // ownership of the expedition; do not also tick it from the desktop.
    public void Save(string folder){lock(gate){spreading=null;world.Save(folder);}}
    // Settled 1001 A: the host's timed save, a slice of region files at a time under the room's lock. True when done.
    Expedition.SavePlan? spreading;
    public bool SaveStep(string folder,long budget){
        lock(gate){
            spreading??=world.BeginSave(folder);
            if(!spreading.Step(budget))return false;
            spreading=null;return true;
        }
    }
    public async Task Serve(Stream connection,int seat,CancellationToken cancel){
        if((uint)seat>=seats.Length)throw new ArgumentOutOfRangeException(nameof(seat));
        var cursor=seats[seat];
        lock(gate){
            if(cursor.Active)throw new InvalidOperationException("Seat in use");
            cursor.Active=true;
        }
        try{
            await Write(connection,new StockHello(id,cursor.Next),cancel);
            while(!cancel.IsCancellationRequested){
                var request=await Receive<StockRequest>(connection,cancel,strict);
                StockReply response;
                lock(gate)response=Apply(cursor,world.Players[seat],request);
                await Write(connection,response,cancel);
            }
        }catch(JsonException invalid){
            throw new InvalidDataException("Invalid stock command",invalid);
        }catch(EndOfStreamException){
            // Never apply partial frames. A completed move can be acknowledged again.
        }finally{lock(gate)cursor.Active=false;}
    }
    public static Task<StockHello> Hello(Stream connection,CancellationToken cancel)=>Receive<StockHello>(connection,cancel);
    public static async Task<StockReply> Exchange(Stream connection,StockRequest request,CancellationToken cancel){
        await Write(connection,request,cancel);
        var reply=await Receive<StockReply>(connection,cancel);
        if(reply.Number!=request.Number)throw new InvalidDataException("Unexpected stock reply");
        return reply;
    }

    StockReply Apply(Cursor cursor,ExplorerState player,StockRequest request){
        if(request.Room!=id)return new(request.Number,StockResult.WrongRoom);
        if(request==cursor.Last)return cursor.Result!;
        if(request.Number!=cursor.Next)return new(request.Number,StockResult.OutOfOrder);
        var reply=Move(player,request);
        cursor.LastPlay=null;cursor.Outcome=null;
        cursor.Last=request;cursor.Result=reply;cursor.Next++;
        return reply;
    }
    StockReply Move(ExplorerState player,StockRequest request){
        var (_,number,action,at,item)=request;
        if(!Enum.IsDefined(action) || !Items.Known(item) || item is Tile.Air or Tile.Floor || !Valley.Inside(at))
            return new(number,StockResult.Invalid);
        var land=world.Land;
        if(player.Creative || !land.NearStorage(player.Eye(),at) || land.Contents(at) is not {} chest)
            return new(number,StockResult.Blocked);
        var result=StockResult.Viewed;
        if(action!=StockAction.Inspect){
            bool take=action is StockAction.Take or StockAction.TakeStack;
            bool stack=action is StockAction.TakeStack or StockAction.StoreStack;
            result=player.MoveStock(land,at,item,take,stack)?StockResult.Moved:StockResult.Blocked;
        }
        StockFace Face(Dictionary<Tile,int> stock){
            var first=FittedStock.First(stock,item);
            return new(stock.GetValueOrDefault(item),first?.Inputs?.Select(t=>t.Item).ToArray()??[],
                first?.WaterUnits??0,first?.Tool);
        }
        return new(number,result,Face(player.Bag),Face(chest));
    }
}
