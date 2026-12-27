using System.Buffers.Binary;

namespace BlockPlacer.Gameplay;

// A connection owns a bounded dictionary of completed designs. A reference is
// sent only after all of its parts have crossed the reliable, ordered stream.
internal sealed class RiversideParts
{
    const int PartBytes=44;
    public const int Minimum=7+PartBytes;
    readonly BlockDesign?[] slots=new BlockDesign[64];
    int nextSlot;
    public Cell? Pending {get;private set;}
    BlockDesign? writing;
    DesignPart[]? reading;
    int offset;
    public void Cancel(){
        Pending=null;writing=null;reading=null;offset=0;
    }
    public int Write(Cell at,BlockDesign shape,Span<byte> dest){
        if(Pending==null){
            int slot=Array.IndexOf(slots,shape);
            if(slot>=0){dest[0]=(byte)slot;return 1;}
            writing=shape;Pending=at;
        }
        int total=writing!.Parts.Count;
        int n=Math.Min(total-offset,(dest.Length-7)/PartBytes);
        dest[0]=(byte)(128+nextSlot);
        BinaryPrimitives.WriteUInt16LittleEndian(dest[1..],(ushort)total);
        BinaryPrimitives.WriteUInt16LittleEndian(dest[3..],(ushort)offset);
        BinaryPrimitives.WriteUInt16LittleEndian(dest[5..],(ushort)n);
        for(int i=0;i<n;i++)Encode(dest[(7+i*PartBytes)..],writing.Parts[offset+i]);
        offset+=n;
        if(offset==total){
            slots[nextSlot]=writing;nextSlot=(nextSlot+1)%slots.Length;Cancel();
        }
        return 7+n*PartBytes;
    }
    public BlockDesign? Read(Cell at,ref ReadOnlySpan<byte> source){
        int key=Take(ref source,1)[0];
        int slot=key&127;
        if(slot>=slots.Length)throw new InvalidDataException("Invalid design slot");
        if(key<128)return slots[slot]??throw new InvalidDataException("Missing design");
        int total=Word(ref source),start=Word(ref source),count=Word(ref source);
        if(total is <1 or >BlockDesign.MaxParts || count==0 || start+count>total)throw new InvalidDataException("Invalid part count");
        if(start==0){Pending=at;reading=new DesignPart[total];offset=0;nextSlot=slot;}
        if(at!=Pending || slot!=nextSlot || reading?.Length!=total || start!=offset)throw new InvalidDataException("Interrupted design");
        for(int i=0;i<count;i++)reading[offset++]=Decode(Take(ref source,PartBytes));
        if(offset<total)return null;
        var shape=slots[slot]=new BlockDesign(reading);
        Cancel();return shape;
    }
    public static ReadOnlySpan<byte> Take(ref ReadOnlySpan<byte> data,int n){
        if(data.Length<n)throw new InvalidDataException("Short edit record");
        var chunk=data[..n];data=data[n..];return chunk;
    }
    public static int Word(ref ReadOnlySpan<byte> data)=>BinaryPrimitives.ReadUInt16LittleEndian(Take(ref data,2));
    static void Encode(Span<byte> data,DesignPart part){
        var a=part.Centre;var b=part.Size;var q=part.Rotation;
        ReadOnlySpan<float> values=[a.X,a.Y,a.Z,b.X,b.Y,b.Z,q.X,q.Y,q.Z,q.W];
        for(int i=0;i<values.Length;i++)BinaryPrimitives.WriteSingleLittleEndian(data[(i*4)..],values[i]);
        BinaryPrimitives.WriteUInt32LittleEndian(data[40..],part.Colour|((uint)part.Form<<24));
    }
    static DesignPart Decode(ReadOnlySpan<byte> data){
        Span<float> v=stackalloc float[10];
        for(int i=0;i<v.Length;i++)v[i]=BinaryPrimitives.ReadSingleLittleEndian(data[(i*4)..]);
        uint paint=BinaryPrimitives.ReadUInt32LittleEndian(data[40..]);
        return new(new(v[0],v[1],v[2]),new(v[3],v[4],v[5]),new(v[6],v[7],v[8],v[9]),paint&0xffffff,(byte)(paint>>24));
    }
}

// Encode the assembly, including its anchor relative to the changed cell.
// Neighbour joins and the gate swing are rebuilt by the normal yard code.
internal static class RiversideBoundary
{
    static readonly string[] materials=BoundaryParts.Materials.Keys.Order(StringComparer.Ordinal).ToArray();
    // Append finishes so existing wire indices remain stable.
    static readonly string[] metals=["copper","gold","iron","steel","diamond"];
    public const int Size=9;
    public static void Write(Span<byte> data,Cell cell,Boundary item){
        data[0]=(byte)(64+item.At.X-cell.X);
        data[1]=(byte)(64+item.At.Y-cell.Y);
        data[2]=(byte)(64+item.At.Z-cell.Z);
        var c=item.Choice;
        BinaryPrimitives.WriteUInt16LittleEndian(data[3..],checked((ushort)Array.IndexOf(materials,c.Material)));
        BinaryPrimitives.WriteUInt16LittleEndian(data[5..],checked((ushort)Array.IndexOf(metals,c.Metal)));
        data[7]=(byte)((c.Width-1)|(item.Turns<<2)|(item.Open?16:0)|(item.Inverted?32:0)|(item.Crafted?64:0));
        data[8]=(byte)((c.Panel?1:0)|(c.Plain?2:0)|(c.Tall?4:0)|(c.Inlay?8:0));
    }
    public static Boundary Read(ReadOnlySpan<byte> data,Cell cell,Tile kind){
        var anchor=cell+new Cell(data[0]-64,data[1]-64,data[2]-64);
        int material=BinaryPrimitives.ReadUInt16LittleEndian(data[3..]),metal=BinaryPrimitives.ReadUInt16LittleEndian(data[5..]);
        int pose=data[7],finish=data[8];
        if(material>=materials.Length || metal>=metals.Length || pose>=128 || finish>=16)
            throw new InvalidDataException("Invalid boundary finish");
        var choice=new BoundaryChoice(materials[material],metals[metal],1+(pose&3),
            (finish&1)!=0,(finish&2)!=0,(finish&4)!=0,(finish&8)!=0);
        return new(anchor,kind,choice,(pose>>2)&3,(pose&16)!=0,(pose&32)!=0,(pose&64)!=0);
    }
}
