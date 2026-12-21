using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

// DiveLane.Wardrobe and Reactions, keyed by name because the games use
// different cast orders. A group is one outfit, with one or more poses.
internal sealed class TownWardrobe
{
    internal const int FirstExtra=8,Width=448,Height=672;
    static readonly Dictionary<string,TownWardrobe> cast=new(StringComparer.OrdinalIgnoreCase){
        ["Lucy"]=new("base|rev1|rev2 rev4|market rev5|portrait-pip|off","0|1||2|3|"),
        ["Vas"]=new("base reply market|off","0123|",1),
        ["Lee"]=new("base reply rev2 rev3 market|off","0123|"),
        ["Clover"]=new("base reply rev2 portrait-clover|off","012|"),
        ["Anna"]=new("base reply|rev1|off|market rev5","0|13||2"),
        ["Cherry"]=new("base reply rev2 rev0|off","0123|",1),
        ["Chesa"]=new("base reply rev2|off","0123|"),
        ["Fiona"]=new("base reply|off|rev1 rev2 rev3 rev0","02||13"),
        ["Justin"]=new("base reply|rev2 rev3 rev1|off","03|12|"),
        ["Kira"]=new("base reply|rev1 rev4|rev3 rev5|off|rev2","0|1|2||3"),
        ["Kora"]=new("base reply|rev3 rev5|rev1 rev4|rev2|off","0|1|2|3|"),
        ["Laura"]=new("base reply|off|rev3 rev5|rev1","0||1|23"),
        ["Lex"]=new("base reply rev3|off","0123|",1),
        ["Luna"]=new("base reply turn|off","0123|"),
        ["Ren"]=new("base reply rev3|off","0123|",1),
        ["Sophie"]=new("base reply|rev1 rev2 rev3 rev4|off","03|12|")
    };
    readonly string[][] groups;
    readonly string[] answers;
    readonly int offset;
    readonly List<string> poses;
    readonly int[] panels=new int[4];
    TownWardrobe(string outfits,string reactions,int offset=0){
        groups=outfits.Split('|').Select(row=>row.Split(' ')).ToArray();
        answers=reactions.Split('|');this.offset=offset;
        poses=groups.SelectMany(row=>row).Where(p=>p is not ("base" or "off")).ToList();
    }
    // Extra strips store full poses followed by the remaining reaction panels.
    // Reuse the original base, first reactions, casual, cave and festival art.
    static TownWardrobe(){
        foreach(var (name,set) in cast){
            int second=TownSheets.SecondReply(name);
            foreach(char c in set.answers.SelectMany(row=>row).Distinct().Order()){
                int panel=c-'0';
                if(panel==0)continue;
                if(panel==second){set.panels[panel]=1;continue;}
                set.panels[panel]=FirstExtra+set.poses.Count;
                set.poses.Add("react"+c);
            }
        }
    }
    internal static IReadOnlyList<string> ExtraFrames(string name)=>cast[name].poses;
    internal static int Novel(string name,string pose){
        int index=cast[name].poses.IndexOf(pose);
        return index<0?-1:FirstExtra+index;
    }
    internal static int Daily(string name,long day,int response){
        var set=cast[name];
        long cycle=(day+set.offset)/set.groups.Length;
        int group=(int)((day+set.offset)%set.groups.Length);
        var choices=set.groups[group];
        string pose=choices[cycle%choices.Length];
        if(pose=="off")return response<0?2:3;
        if(response<0)return pose=="base"?-1:FirstExtra+set.poses.IndexOf(pose);
        string options=set.answers[group];
        // Both of Lucy's aqua poses are full cards. Lee keeps his goggles.
        if(options.Length==0)return FirstExtra+set.poses.IndexOf(pose=="rev2"?"rev4":"rev2");
        if(name.Equals("Lee",StringComparison.OrdinalIgnoreCase))options=pose is "rev3" or "market"?"13":"02";
        int panel=options[(int)((cycle+response)%options.Length)]-'0';
        return set.panels[panel];
    }
}
