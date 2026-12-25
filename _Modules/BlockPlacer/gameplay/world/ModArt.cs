using System.Buffers.Binary;
using System.IO.Compression;
namespace BlockPlacer.Gameplay;

// A mod's own pictures: icons/<use>.<form>.<variant>.png (square, 16 to 64 pixels) and, for a #block item,
// blocks/<use>.<form>.<variant>.png (16 x 16) with optional .top, .side and .bottom. Decoded here, never by the
// window; a bad file is named in load.txt and the item keeps its fallback (MODDING.md, Icons and blocks).
public static class ModArt
{
    public const int MaxBytes=64*1024,IconMin=16,IconMax=64,TextureSide=16;
    public const string IconFolder="icons",BlockFolder="blocks",BlockTag="block";
    // Pixels are 0xAARRGGBB, row by row from the top.
    public sealed record Picture(int Width,int Height,int[] Pixels);
    static readonly Dictionary<ItemId,Picture> icons=[];
    // Face groups: 0 top, 1 bottom, 2 sides.
    static readonly Dictionary<(ItemId Id,int Group),Picture> faces=[];
    static readonly object gate=new();

    static ItemId? Live(Tile t)=>Items.IsMod(t) && Items.Known(t) && !Items.Placeholder(t)?Items.Id(t):null;
    public static Picture? Icon(Tile t){lock(gate)return Live(t) is {} id?icons.GetValueOrDefault(id):null;}
    // A mod item tagged #block is placed and broken as a full cube.
    public static bool Block(Tile t)=>Live(t)!=null && Items.Has(t,BlockTag);
    // Recipes and patterns take a mod's item once it can be shown: an icon, or a block drawn as a cube.
    public static bool HasArt(Tile t){lock(gate)return Live(t) is {} id && (icons.ContainsKey(id) || Items.Has(t,BlockTag));}
    public static int Group(int side)=>side<2?side:2;
    // The texture of one face of a mod block, side numbered as the renderer does (0 top, 1 bottom, then sides). Null shows the fallback.
    public static Picture? Face(Tile t,int side){
        lock(gate)return Block(t) && faces.TryGetValue((Items.Id(t),Group(side)),out var p)?p:null;
    }
    // In a shared world the other player's game may number mod items differently, so a mod block is sent as flagstone.
    public static Tile Shared(Tile t)=>Items.IsMod(t)?Tile.Flagstone:t;

    static string Name(ItemId id)=>id.Use+"."+id.Form+"."+id.Variant;
    // Reads the pictures of every item the mod has loaded; anything missing or bad keeps its fallback with a line for load.txt.
    public static IReadOnlyList<string> Load(string mod,string folder){
        List<string> said=[];
        lock(gate){
            foreach(var id in icons.Keys.Where(i=>i.Mod==mod).ToList())icons.Remove(id);
            foreach(var key in faces.Keys.Where(k=>k.Id.Mod==mod).ToList())faces.Remove(key);
            foreach(var e in Items.All(mod+":-:-:-")){
                var name=Name(e.Id);
                if(Read(Path.Combine(IconFolder,name+".png"),IconMin,IconMax,false) is {} icon)icons[e.Id]=icon;
                if(!e.Tags.Contains(BlockTag))continue;
                var all=Read(Path.Combine(BlockFolder,name+".png"),TextureSide,TextureSide,true);
                var top=Read(Path.Combine(BlockFolder,name+".top.png"),TextureSide,TextureSide,true)??all;
                var side=Read(Path.Combine(BlockFolder,name+".side.png"),TextureSide,TextureSide,true)??all;
                var bottom=Read(Path.Combine(BlockFolder,name+".bottom.png"),TextureSide,TextureSide,true)??all??top;
                if(top!=null)faces[(e.Id,0)]=top;
                if(bottom!=null)faces[(e.Id,1)]=bottom;
                if(side!=null)faces[(e.Id,2)]=side;
                if(top==null || bottom==null || side==null)said.Add(mod+": "+e.Id+" has no block texture for every face; the rest show the fallback");
            }
        }
        return said;
        Picture? Read(string relative,int min,int max,bool opaque){
            var path=Path.Combine(folder,relative);
            try{
                if(!File.Exists(path))return null;
                if(new FileInfo(path).Length>MaxBytes)throw new InvalidDataException("larger than "+MaxBytes/1024+" KiB");
                var p=Decode(File.ReadAllBytes(path),min,max);
                if(opaque)for(int i=0;i<p.Pixels.Length;i++)p.Pixels[i]|=unchecked((int)0xff000000);
                else if(!p.Pixels.Any(c=>(uint)c>=0x60000000u))throw new InvalidDataException("no visible pixels");
                return p;
            }catch(Exception e) when(e is InvalidDataException or IOException or UnauthorizedAccessException){
                said.Add(mod+": "+relative.Replace('\\','/')+" not used, "+e.Message);
                return null;
            }
        }
    }

    static readonly uint[] crcTable=Enumerable.Range(0,256).Select(n=>{
        uint c=(uint)n;
        for(int k=0;k<8;k++)c=(c&1)!=0?0xEDB88320u^(c>>1):c>>1;
        return c;
    }).ToArray();
    static uint Crc(ReadOnlySpan<byte> data){
        uint c=0xffffffffu;
        foreach(var b in data)c=crcTable[(c^b)&255]^(c>>8);
        return c^0xffffffffu;
    }
    static readonly byte[] signature=[137,80,78,71,13,10,26,10];

    // 8-bit grey, RGB, palette, grey with alpha and RGBA, not interlaced. Size is checked before anything is inflated.
    public static Picture Decode(byte[] png,int min,int max){
        if(png.Length>MaxBytes || png.Length<33 || !png.AsSpan(0,8).SequenceEqual(signature))throw new InvalidDataException("not a PNG");
        int at=8,width=0,height=0,type=-1;
        byte[]? palette=null,alpha=null;
        var packed=new MemoryStream();
        bool ended=false;
        while(!ended){
            if(at+12>png.Length)throw new InvalidDataException("cut short");
            int length=BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(at));
            if(length<0 || at+12+length>png.Length)throw new InvalidDataException("cut short");
            var kind=System.Text.Encoding.ASCII.GetString(png,at+4,4);
            var body=png.AsSpan(at+8,length);
            if(Crc(png.AsSpan(at+4,4+length))!=BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(at+8+length)))throw new InvalidDataException("damaged ("+kind+")");
            if(at==8 && kind!="IHDR")throw new InvalidDataException("not a PNG");
            switch(kind){
                case "IHDR":
                    if(length!=13)throw new InvalidDataException("bad header");
                    width=BinaryPrimitives.ReadInt32BigEndian(body);height=BinaryPrimitives.ReadInt32BigEndian(body[4..]);
                    type=body[9];
                    if(body[8]!=8 || type is not (0 or 2 or 3 or 4 or 6) || body[10]!=0 || body[11]!=0 || body[12]!=0)
                        throw new InvalidDataException("needs 8 bits a channel, not interlaced");
                    if(width!=height || width<min || width>max)
                        throw new InvalidDataException(min==max?"must be "+min+" x "+min+" pixels":"must be square, "+min+" to "+max+" pixels");
                    break;
                case "PLTE":palette=body.ToArray();break;
                case "tRNS":alpha=body.ToArray();break;
                case "IDAT":packed.Write(body);break;
                case "IEND":ended=true;break;
            }
            at+=12+length;
        }
        if(type<0 || packed.Length==0 || type==3 && (palette==null || palette.Length%3!=0))throw new InvalidDataException("no picture");
        int channels=type switch{0=>1,2=>3,3=>1,4=>2,_=>4};
        int stride=width*channels;
        var raw=new byte[height*(stride+1)];
        packed.Position=0;
        try{
            using var z=new ZLibStream(packed,CompressionMode.Decompress);
            // Never inflates past the size the header gave, so a small file can't unpack into a large one.
            z.ReadExactly(raw);
        }catch(Exception e) when(e is EndOfStreamException or InvalidDataException){throw new InvalidDataException("damaged picture data");}
        var pixels=new int[width*height];
        var prior=new byte[stride];var row=new byte[stride];
        for(int y=0;y<height;y++){
            int filter=raw[y*(stride+1)];
            var line=raw.AsSpan(y*(stride+1)+1,stride);
            for(int i=0;i<stride;i++){
                int a=i>=channels?row[i-channels]:0,b=prior[i],c=i>=channels?prior[i-channels]:0;
                int p=a+b-c,pa=Math.Abs(p-a),pb=Math.Abs(p-b),pc=Math.Abs(p-c);
                row[i]=(byte)(line[i]+filter switch{
                    0=>0,1=>a,2=>b,3=>(a+b)/2,
                    4=>pa<=pb && pa<=pc?a:pb<=pc?b:c,
                    _=>throw new InvalidDataException("bad row filter")
                });
            }
            for(int x=0;x<width;x++){
                int o=x*channels;
                uint r,g,bl,al=255;
                switch(type){
                    case 0:r=g=bl=row[o];break;
                    case 4:r=g=bl=row[o];al=row[o+1];break;
                    case 2:r=row[o];g=row[o+1];bl=row[o+2];break;
                    case 3:
                        int k=row[o];
                        if(k*3+2>=palette!.Length)throw new InvalidDataException("colour outside the palette");
                        r=palette[k*3];g=palette[k*3+1];bl=palette[k*3+2];
                        if(alpha!=null && k<alpha.Length)al=alpha[k];
                        break;
                    default:r=row[o];g=row[o+1];bl=row[o+2];al=row[o+3];break;
                }
                pixels[y*width+x]=unchecked((int)(al<<24|r<<16|g<<8|bl));
            }
            (prior,row)=(row,prior);
        }
        return new(width,height,pixels);
    }

    // RGBA, for checks and tools that make test pictures in code.
    public static byte[] Encode(Picture p){
        var raw=new byte[p.Height*(p.Width*4+1)];
        for(int y=0;y<p.Height;y++)for(int x=0;x<p.Width;x++){
            uint c=(uint)p.Pixels[y*p.Width+x];
            int o=y*(p.Width*4+1)+1+x*4;
            raw[o]=(byte)(c>>16);raw[o+1]=(byte)(c>>8);raw[o+2]=(byte)c;raw[o+3]=(byte)(c>>24);
        }
        var packed=new MemoryStream();
        using(var z=new ZLibStream(packed,CompressionLevel.Optimal,true))z.Write(raw);
        var file=new MemoryStream();
        file.Write(signature);
        void Chunk(string kind,ReadOnlySpan<byte> body){
            Span<byte> four=stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(four,body.Length);file.Write(four);
            var named=new byte[4+body.Length];
            System.Text.Encoding.ASCII.GetBytes(kind,named);body.CopyTo(named.AsSpan(4));
            file.Write(named);
            BinaryPrimitives.WriteUInt32BigEndian(four,Crc(named));file.Write(four);
        }
        var header=new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header,p.Width);BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4),p.Height);
        header[8]=8;header[9]=6;
        Chunk("IHDR",header);Chunk("IDAT",packed.ToArray());Chunk("IEND",[]);
        return file.ToArray();
    }
}
