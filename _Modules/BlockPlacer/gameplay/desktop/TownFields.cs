namespace BlockPlacer.Workshop;

internal sealed partial class TownLife
{
    internal static readonly string[] Seasons=["Spring","Summer","Autumn","Winter"];
    internal static readonly string[] Seeds=["Carrot","Lettuce","Herbs","Garlic","Zucchini","Tomato","Potato","Capsicum","Chilli"];
    internal static readonly int[] Best=[0,1,0,3,1,2,3,2,1];
    internal static readonly int[] Seconds=[32,22,25,66,30,40,46,43,48];
    internal int Season=>(Day-1)/2%4;
    internal sealed class Fields
    {
        public int Seed {get;set;}
        public int Grain {get;set;}=6;
        public int Fed {get;set;}
        public int Eggs {get;set;}
        public int Fruit {get;set;}=4;
        public int Pick {get;set;}
        public bool Drip {get;set;}
        public bool Crate {get;set;}
        public int[] Types {get;set;}=[5,5,5,5,5,5,7,7,7,7,7,7];
        public int[] Due {get;set;}=new int[12];
        public int[] Basket {get;set;}=new int[9];
        public bool Valid()=>Seed is >=0 and <9 && Grain>=0 && Fed>=0 && Eggs is >=0 and <=12 && Fruit is >=0 and <=8 &&
            Types is {Length:12} && Types.All(n=>n is >=0 and <9) && Due is {Length:12} &&
            Basket is {Length:9} && Basket.All(n=>n>=0);
    }
    internal Fields Field=new();
    internal int Total=>Time+Day*750;
    internal bool InPen=>PlayerArea==-1 && Player.X is >-45 and <-35 && Player.Z is >11 and <17;
    internal bool NearBeds=>PlayerArea==-1 && Player.X is >-62 and <-50 && Player.Z is >8 and <16;
    void FieldDay(){
        if(Field.Fed==Day-1)Field.Eggs=Math.Min(12,Field.Eggs+2);
        if(Season is 1 or 2)Field.Fruit=Math.Min(8,Field.Fruit+3);
    }
    void Water(int i){
        int plant=Field.Types[i],span=Seconds[plant];
        Field.Due[i]=Total+(Best[plant]==Season?(span*3+2)/4:span);
    }
    void Irrigate(){
        for(int i=0;i<12;i++){
            if(Beds[i] is 0 or 3)continue;
            int due=Field.Due[i];
            if(due==0 && (Field.Drip || Season!=3 && Day%6==0))Water(i);
            if(due<=0 || due>Total)continue;
            Beds[i]++;Field.Due[i]=0;
        }
    }
    internal string Tend(int i){
        if(i is <0 or >=12 || PlayerArea!=-1 || Math.Pow(Player.X+58.5-i%6,2)+Math.Pow(Player.Z-11.5-i/6,2)>16)
            return "Move closer to the bed.";
        if(Beds[i]==0){
            if(Field.Grain==0)return "Buy seed at Lucy’s.";
            Field.Grain--;Field.Types[i]=Field.Seed;Beds[i]=1;Water(i);
            return Seeds[Field.Seed]+" planted and watered.";
        }
        int plant=Field.Types[i];
        if(Beds[i]==3){
            Field.Basket[plant]++;Beds[i]=0;Field.Due[i]=0;
            return Seeds[plant]+" picked.";
        }
        if(Field.Due[i]!=0)return "Already watered.";
        Water(i);return "Watered "+Seeds[plant]+".";
    }
    internal string Drip(){
        if(!NearBeds || Field.Drip)return "Check the field.";
        if(Goods.Bars<1 || Boards<2)return "Bring two boards and one iron.";
        Goods.Bars--;Boards-=2;Field.Drip=true;Irrigate();return "All twelve beds connected.";
    }
    internal string Feed(){
        if(!InPen || Field.Fed==Day)return "The hens are settled.";
        if(Field.Grain==0)return "Buy grain at Lucy’s.";
        Field.Grain--;Field.Fed=Day;return "Hens fed. Check the nests tomorrow.";
    }
    internal string PickFruit(){
        if(!AtPost("fruit") || Field.Fruit==0 || Field.Pick==Day)return "Leave the rest for tomorrow.";
        Field.Fruit--;Field.Pick=Day;Snacks++;return "Orchard fruit packed.";
    }
}
