using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BlockPlacer.Gameplay;

// A world save writes tiles as numbers. A mod item's number holds only in one session, so a save that uses any keeps
// this table, with the mods loaded when it was written (name and mod.txt version).
public sealed record ModItem(ushort Number,string Id);
public sealed record ModTable(string[]? Mods,ModItem[]? Items);

// Writes tiles as the game always has (numbers, and names as dictionary keys) and notes each mod number written;
// reads a save's mod numbers through its table onto this session's numbers.
public sealed class TileNumbers:JsonConverter<Tile>
{
    [ThreadStatic] static Dictionary<ushort,Tile>? reading;
    [ThreadStatic] static HashSet<Tile>? writing;

    // Serializes with every mod number written gathered for the table.
    public static T Gather<T>(Func<T> write,out HashSet<Tile> used){
        var outer=writing;
        writing=used=[];
        try{return write();}finally{writing=outer;}
    }
    public static T Through<T>(Dictionary<ushort,Tile> map,Func<T> read){
        var outer=reading;
        reading=map;
        try{return read();}finally{reading=outer;}
    }
    // The table of a JSON object, read ahead of the rest so every tile in it maps as it is read.
    public static ModTable? TableIn(byte[] json,string property){
        var r=new Utf8JsonReader(json);
        if(!r.Read() || r.TokenType!=JsonTokenType.StartObject)return null;
        while(r.Read() && r.TokenType==JsonTokenType.PropertyName){
            bool table=r.ValueTextEquals(property);
            if(!r.Read())return null;
            if(table)return r.TokenType==JsonTokenType.Null?null:JsonSerializer.Deserialize<ModTable>(ref r);
            r.Skip();
        }
        return null;
    }

    static Tile Map(ushort n){
        if(n<Items.ModStart)return (Tile)n;
        // A mod number with no id behind it can't be any item: the file is damaged.
        return reading!=null && reading.TryGetValue(n,out var t)?t:throw new JsonException("Mod number "+n+" is not in the save's table");
    }
    static void Seen(Tile t){if(Items.IsMod(t))writing?.Add(t);}
    public override Tile Read(ref Utf8JsonReader r,Type type,JsonSerializerOptions options)=>
        r.TokenType==JsonTokenType.Number && r.TryGetUInt16(out var n)?Map(n):throw new JsonException("A tile is a number");
    public override void Write(Utf8JsonWriter w,Tile value,JsonSerializerOptions options){Seen(value);w.WriteNumberValue((ushort)value);}
    public override Tile ReadAsPropertyName(ref Utf8JsonReader r,Type type,JsonSerializerOptions options){
        var text=r.GetString()??"";
        if(ushort.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out var n))return Map(n);
        return Enum.TryParse<Tile>(text,true,out var t) && Enum.IsDefined(t)?t:throw new JsonException("Unknown tile "+text);
    }
    public override void WriteAsPropertyName(Utf8JsonWriter w,Tile value,JsonSerializerOptions options){
        Seen(value);
        w.WritePropertyName(Enum.IsDefined(value)?value.ToString():((ushort)value).ToString(CultureInfo.InvariantCulture));
    }
}
