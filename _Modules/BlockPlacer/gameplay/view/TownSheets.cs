namespace BlockPlacer.Rendering;

// The Neoni Town character sheets are embedded in this library rather than the game's own DLL.
// Details moved to external AV file.
public static class TownSheets
{
    public static Stream Open(string name)=>
        typeof(TownSheets).Assembly.GetManifestResourceStream("Town/dive-walk-"+name+".png")
        ?? throw new FileNotFoundException("Neoni Town sheet missing: "+name);
}
