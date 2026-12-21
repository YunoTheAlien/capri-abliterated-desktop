namespace BlockPlacer.Rendering;

// Store installs resolve the signed shared map. Standalone workshop builds use embedded art.
public static class TownSheets
{
    public static int SecondReply(string name)=>name.ToLowerInvariant() switch{
        "vas" or "cherry" or "chesa" or "lex" or "luna" or "ren" or "clover"=>1,
        "lee" or "fiona"=>2,"justin" or "sophie"=>3,_=>-1
    };
    public static Stream Portrait(string name,string extension){
        var path=DesktopNeon.Residents.ResidentAssets.FileFor("Portraits",name.ToLowerInvariant()+extension);
        if(File.Exists(path))return File.OpenRead(path);
        var key="Town/"+name.ToLowerInvariant()+extension;
        return typeof(TownSheets).Assembly.GetManifestResourceStream(key)
            ?? typeof(BlockPlacer.Gameplay.Valley).Assembly.GetManifestResourceStream(key)
            ?? throw new FileNotFoundException("Neoni Town portrait missing: "+name);
    }
    public static Stream Open(string name){
        var path=DesktopNeon.Residents.ResidentAssets.FileFor("Sheets","dive-walk-"+name+".png");
        if(File.Exists(path))return File.OpenRead(path);
        return typeof(TownSheets).Assembly.GetManifestResourceStream("Town/dive-walk-"+name+".png")
            ?? typeof(BlockPlacer.Gameplay.Valley).Assembly.GetManifestResourceStream("Town/dive-walk-"+name+".png")
            ?? throw new FileNotFoundException("Neoni Town sheet missing: "+name);
    }
}
