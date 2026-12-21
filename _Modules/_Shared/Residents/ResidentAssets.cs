using System;
using System.IO;
using System.Collections.Generic;

namespace DesktopNeon.Residents;

// The signed launcher verifies both the map and every referenced file before starting the game.
public static class ResidentAssets
{
    static readonly Lazy<Dictionary<string,string>?> Index=new(ReadIndex);
    static Dictionary<string,string>? ReadIndex(){
        var index=Path.Combine(AppContext.BaseDirectory,"SharedAssets.txt");
        if(!File.Exists(index))return null; // unpackaged build
        var root=new DirectoryInfo(AppContext.BaseDirectory).Parent?.Parent?.Parent;
        if(root?.Name!="pluginsApps")throw new InvalidDataException("Unexpected game location.");
        var files=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var line in File.ReadLines(index)){
            var parts=line.Split(' ','/');
            if(parts.Length!=4 || parts[0].Length==0 ||
                !System.Text.RegularExpressions.Regex.IsMatch(parts[1],@"\A[A-Za-z0-9-]+(?:\.[a-z]+){1,2}\z") ||
                !System.Text.RegularExpressions.Regex.IsMatch(parts[2],@"\A[A-Za-z]+\z") ||
                !System.Text.RegularExpressions.Regex.IsMatch(parts[3],@"\A[a-f0-9]{20}\z"))
                throw new InvalidDataException("Invalid resident library entry.");
            files.Add(parts[0]+"/"+parts[1],Path.Combine(root.FullName,"_Shared","assets",parts[2],parts[3],parts[1]));
        }
        return files;
    }

    public static string FileFor(string group,string leaf){
        if(Path.GetFileName(leaf)!=leaf || leaf is "." or "..")throw new InvalidDataException("Unexpected asset name.");
        return Index.Value is {} assets
            ? assets.GetValueOrDefault(group+"/"+leaf)??throw new FileNotFoundException(group+"/"+leaf)
            : Path.Combine(AppContext.BaseDirectory,group,leaf);
    }
}
