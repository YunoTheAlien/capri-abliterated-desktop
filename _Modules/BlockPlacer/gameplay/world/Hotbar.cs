using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class ExplorerState
{
    public const int PageCount=9,BindingCount=9;
    // The original pair of rows remains page one in existing expedition files.
    public Tile[] Slots {get;set;}=new Tile[BindingCount];
    public Tile[] Palette {get;set;}=[Grass,Dirt,Stone,Cobble,Log,Planks,Brick,Glass,Shingle];
    static Tile[][] Pages()=>Enumerable.Range(1,PageCount-1).Select(_=>new Tile[BindingCount]).ToArray();
    public Tile[][] ExtraSlots {get;set;}=Pages();
    public Tile[][] ExtraPalette {get;set;}=Pages();
    public int SurvivalPage {get;set;}
    public int CreativePage {get;set;}
    public int ActivePage()=>Creative?CreativePage:SurvivalPage;
    public void SelectPage(int page){
        if(page is <0 or >=PageCount)return;
        if(Creative)CreativePage=page;else SurvivalPage=page;
    }
    Tile[] Row(bool creative,int page)=>page==0?(creative?Palette:Slots):(creative?ExtraPalette:ExtraSlots)[page-1];
    public Tile[] Bar()=>Row(Creative,ActivePage());
    public Tile BuildChoice {get;set;}
    public Tile Held()=>Selected<BindingCount?Bar()[Selected]:Air;
    // A filled crystal is a shortcut to one animal, never an empty stack.
    public Dictionary<int,long> SoulSlots {get;set;}=[];
    int Address(int slot)=>(ActivePage()+(Creative?PageCount:0))*BindingCount+slot;
    public long? SoulAt(int slot)=>slot is >=0 and <BindingCount && Bar()[slot]==Air &&
        SoulSlots.TryGetValue(Address(slot),out var id)?id:null;
    public void UnbindSoul(long id){
        foreach(var pair in SoulSlots.Where(e=>e.Value==id).ToArray())SoulSlots.Remove(pair.Key);
    }
    int EmptySlot(bool creative,int page){
        int start=(page+(creative?PageCount:0))*BindingCount;
        var row=Row(creative,page);
        for(int i=0;i<BindingCount;i++)if(row[i]==Air && !SoulSlots.ContainsKey(start+i))return i;
        return -1;
    }
    public bool EquipSoul(Animal pet,int seat,int? at=null){
        if(pet.Owner!=seat || seat<0 || pet.Stand!=null || pet.Converter!=null || at is <0 or >=BindingCount)return false;
        int old=SoulSlots.Where(e=>e.Value==pet.Id && (e.Key>=PageCount*BindingCount)==Creative)
            .Select(e=>e.Key).FirstOrDefault(-1);
        if(at==null && old>=0){SelectPage(old/BindingCount%PageCount);Selected=old%BindingCount;return true;}
        int slot=at??EmptySlot(Creative,ActivePage());
        if(slot<0)slot=Math.Min(Selected,BindingCount-1);
        int key=Address(slot);
        if(key==old)return true;
        if(old>=0){
            Row(Creative,old/BindingCount%PageCount)[old%BindingCount]=Bar()[slot];
            if(SoulSlots.TryGetValue(key,out var other))SoulSlots[old]=other;
            else SoulSlots.Remove(old);
        }
        Bar()[slot]=Air;SoulSlots[key]=pet.Id;Selected=slot;
        return true;
    }

    internal bool ValidHotbars(){
        if(SoulSlots==null || SoulSlots.Keys.Any(k=>k<0 || k>=2*PageCount*BindingCount))return false;
        if(BuildChoice!=Air && !Valley.CanPlace(BuildChoice))return false;
        if(SurvivalPage is <0 or >=PageCount || CreativePage is <0 or >=PageCount ||
            ExtraSlots?.Length!=PageCount-1 || ExtraPalette?.Length!=PageCount-1)return false;
        bool Valid(bool creative){
            var seen=new HashSet<Tile>();
            for(int p=0;p<PageCount;p++){
                var row=Row(creative,p);
                if(row?.Length!=BindingCount)return false;
                for(int i=0;i<BindingCount;i++)
                    if(row[i]!=Air && SoulSlots.ContainsKey(((creative?PageCount:0)+p)*BindingCount+i))return false;
                foreach(var t in row)
                    if(t!=Air && (!seen.Add(t) || !(creative && t!=Letterbox?Valley.CreativeItem(t):Bag.ContainsKey(t))))return false;
            }
            return true;
        }
        return Valid(false) && Valid(true);
    }
    (int Page,int Slot) FindBinding(bool creative,Tile item){
        for(int p=0;p<PageCount;p++){
            int i=Array.IndexOf(Row(creative,p),item);
            if(i>=0)return(p,i);
        }
        return(-1,-1);
    }
    public void Assign(int slot,Tile item){
        if(slot is <0 or >=BindingCount || (item!=Air && !(Creative && item!=Letterbox?Valley.CreativeItem(item):Bag.ContainsKey(item))))return;
        var row=Bar();
        bool displaced=SoulSlots.Remove(Address(slot),out long pet);
        if(item!=Air){
            var old=FindBinding(Creative,item);
            if(old.Page>=0)Row(Creative,old.Page)[old.Slot]=row[slot];
            if(old.Page>=0 && displaced)SoulSlots[(old.Page+(Creative?PageCount:0))*BindingCount+old.Slot]=pet;
        }
        row[slot]=item;
        Selected=slot;
    }
    public void Give(Tile t,int count=1){
        Bag[t]=Bag.GetValueOrDefault(t)+count;
        var row=Row(false,SurvivalPage);
        int slot=EmptySlot(false,SurvivalPage);
        if(slot>=0 && FindBinding(false,t).Page<0)row[slot]=t;
    }
    internal void Spend(Tile t,int count=1,List<PartRun>? taken=null){
        FittedStock.Remove(Bag,t,count,taken);
        if((Bag[t]-=count)>0)return;
        Bag.Remove(t);
        if(t==Letterbox){
            var plan=FindBinding(true,t);
            if(plan.Page>=0)Row(true,plan.Page)[plan.Slot]=Air;
        }
        var old=FindBinding(false,t);
        if(old.Page>=0)Row(false,old.Page)[old.Slot]=Air;
    }
    public void Equip(Tile item){
        if(item!=Air){
            var old=FindBinding(Creative,item);
            if(old.Page>=0){SelectPage(old.Page);Selected=old.Slot;return;}
        }
        int slot=EmptySlot(Creative,ActivePage());
        Assign(slot>=0?slot:Math.Min(Selected,BindingCount-1),item);
    }
}
