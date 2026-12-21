using System.Buffers.Binary;
using System.Text.Json;

namespace BlockPlacer.Gameplay;

// Shared by native Riverside sessions and the original room compatibility tests.
public static class MessageFrames
{
    // Only outgoing world snapshots carry the nearby crowd and Town dialogue.
    // Leave the smaller limit in place for all incoming player requests.
    static int FrameLimit<T>()=>typeof(T)==typeof(PlayReply)?32768:16384;
    public static async Task<T> Receive<T>(Stream stream,CancellationToken cancel,JsonSerializerOptions? options=null)
    {
        var header=new byte[4];
        await stream.ReadExactlyAsync(header,cancel);
        var size=BinaryPrimitives.ReadInt32LittleEndian(header);
        if(size<=0 || size>FrameLimit<T>())throw new InvalidDataException("Invalid message size");
        var bytes=new byte[size];
        await stream.ReadExactlyAsync(bytes,cancel);
        return JsonSerializer.Deserialize<T>(bytes,options) ?? throw new InvalidDataException("Missing message");
    }
    public static async Task Write<T>(Stream stream,T data,CancellationToken cancel)
    {
        var bytes=JsonSerializer.SerializeToUtf8Bytes(data);
        if(bytes.Length>FrameLimit<T>())throw new InvalidDataException("Message too long");
        var header=new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(header,bytes.Length);
        await stream.WriteAsync(header,cancel);
        await stream.WriteAsync(bytes,cancel);
        await stream.FlushAsync(cancel);
    }
}
