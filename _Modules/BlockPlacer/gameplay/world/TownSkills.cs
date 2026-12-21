namespace BlockPlacer.Gameplay;

// TownSkills' eight saved indices, then the extra Riverside construction skill.
// The worksite owns validation, payment and output. A resident learns only
// after the world has committed the action, once regardless of batch size.
public enum ResidentSkill { Farming,Fishing,Cooking,Crafting,Mining,Foraging,Smithing,Husbandry,Building }
public sealed class ResidentPractice
{
    const int Count=(int)ResidentSkill.Building+1;
    public const int Step=5,Maximum=500;
    public int[] Experience {get;init;}=new int[Count];
    public long Day {get;set;}
    public int Stress {get;set;}
    public long LastBreak {get;set;}=-1;
    public bool BuiltHome {get;set;}
    public int Level(ResidentSkill skill)=>Experience[(int)skill]/Step;
    public bool Valid()=>Experience is {Length:Count} && Experience.All(x=>x is >=0 and <=Maximum) &&
        Day>=0 && LastBreak>=-1 && LastBreak<=Day && Stress is >=0 and <=6;
    // TownLife increments stress on days after a missed break. Resolve elapsed
    // days lazily so distant settlements never need a daily map-wide sweep.
    public int StressAt(long day)=>Math.Min(6,Stress+(int)Math.Clamp(day-Day-(Day==LastBreak?1:0),0,6));
    internal void Record(long day,ResidentSkill? skill,bool rest){
        Stress=StressAt(day);Day=day;
        if(rest && LastBreak!=day){LastBreak=day;Stress=Math.Max(0,Stress-3);}
        if(skill is {} subject && Experience[(int)subject]<Maximum)Experience[(int)subject]++;
    }
    public string Report(){
        var lines=Enum.GetValues<ResidentSkill>().Where(skill=>Experience[(int)skill]>0)
            .OrderByDescending(skill=>Experience[(int)skill]).Select(skill=>{
                int xp=Experience[(int)skill];
                return $"{skill}   ·   Lv {Level(skill)}   "+(xp==Maximum?"Max":$"{xp%Step} / {Step}");
            });
        return string.Join("      ",lines);
    }
}

public sealed partial class Valley
{
    void CompletedHouse(Tenant? owner){
        if(owner is not {Named:true} || owner.Practice?.BuiltHome==true)return;
        Practise(owner,ResidentSkill.Building);
        owner.Practice!.BuiltHome=true;
    }
    void Practise(Tenant? worker,ResidentSkill? skill,bool rest=false){
        if(worker is not {Named:true})return;
        (worker.Practice??=new(){Day=MarketDay}).Record(MarketDay,skill,rest);
    }
}
