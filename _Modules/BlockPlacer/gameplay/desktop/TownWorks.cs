using System.Numerics;

namespace BlockPlacer.Workshop;

internal sealed partial class TownLife
{
    internal sealed class Ledger
    {
        public int Coins {get;set;}=8;
        public int Timber {get;set;}=2;
        public int Stone {get;set;}
        public int Bars {get;set;}
        public int Logs {get;set;}
        public bool Hauling {get;set;}
        public int Planks {get;set;}
        public int Rock {get;set;}
        public int Iron {get;set;}
        public int Fish {get;set;}
        public int Blade {get;set;}
        public int Rod {get;set;}
        public int Cast {get;set;}=-1;
        public int Mined {get;set;}
        public int[] Stage {get;set;}=new int[4];
        public int[] Paid {get;set;}=new int[4];
        public int[] Help {get;set;}=new int[4];
        public int[] Last {get;set;}=new int[4];
        public bool Valid(){
            if(Stage is not {Length:4} || Paid is not {Length:4} || Help is not {Length:4} || Last is not {Length:4})return false;
            int[] amounts=[Coins,Timber,Stone,Bars,Logs,Planks,Rock,Iron,Fish,Mined];
            return amounts.All(n=>n>=0) && Blade is >=0 and <=3 && Rod is >=0 and <=3 &&
                Stage.All(n=>n is >=0 and <=3) && Paid.All(n=>n is >=0 and <=4) && Help.All(n=>n is >=0 and <=3);
        }
    }
    internal Ledger Goods=new();
    internal static readonly string[] Sites=["Cedar mill","Glowpool quarry","Mulberry joinery","Lee’s smithy"];
    internal static readonly string[] Builds=["Receiving counter","Stock fittings","Work bench"];
    internal static readonly string[] Stations=["carriage","quarry","bench","forge"];
    internal bool AtPost(string key,float radius=3){
        if(PlayerArea!=-1 || Seated)return false;
        var spot=Roads.Points[key].Feet;
        return Vector3.DistanceSquared(Player,spot)<=radius*radius && Roads.Visible(Player,spot,-1);
    }
    internal int Project{
        get{
            if(PlayerArea!=-1 || Seated)return -1;
            for(int i=0;i<Stations.Length;i++){
                if(AtPost(Stations[i]))return i;
                var (x,z)=KyotoKitchen.Yards[i];
                var front=new Vector3(x*.001f+.65f,KyotoKitchen.Floor,z*.001f+.8f);
                if(Vector3.DistanceSquared(Player,front)<4 && Roads.Visible(Player,front,-1))return i;
            }
            return -1;
        }
    }
    // A crew can pledge local stock only after the player has chosen the job.
    void Delivery(Resident p){
        var g=Goods;
        int site=Array.IndexOf(Stations,p.At.Key);
        if(p.Activity=="Morning errand"){
            if(p.At.Key=="lumber" && g.Logs<8)g.Hauling=true;
            if(site==1){
                g.Rock=Math.Min(12,g.Rock+2+g.Stage[1]);
                if(g.Iron<6)g.Iron++;
            }
        }
        if(site<0)return;
        if(site==0 && g.Logs>0 && g.Planks<12){
            g.Logs--;g.Planks=Math.Min(12,g.Planks+2+g.Stage[0]);
        }
        if(g.Paid[site]==0 || g.Last[site]==Day || g.Help[site]>g.Stage[site])return;
        if(site%2==0 && g.Planks>0)g.Planks--;
        else if(site%2==1 && g.Rock>0)g.Rock--;
        else return;
        g.Last[site]=Day;g.Help[site]++;
    }
    internal string Contribute(int i){
        if(i<0 || i!=Project)return "Stand by the work station.";
        var g=Goods;
        int stage=g.Stage[i];
        if(stage==3)return "The workshop is complete.";
        if(g.Paid[i]<stage+2){
            if(i%2==0 && Boards>0)Boards--;
            else if(i%2==1 && g.Stone>0)g.Stone--;
            else return i%2==0?"Bring a board.":"Bring stone.";
            g.Paid[i]++;
            return "Material set aside. The crew can now help during their shift.";
        }
        if(g.Help[i]<=stage)return "Waiting for the crew’s delivery.";
        g.Stage[i]++;g.Paid[i]=g.Help[i]=0;
        return Builds[stage]+" fitted at "+Sites[i]+".";
    }
    internal string Forge(bool rod){
        if(!AtPost("forge"))return "Use Lee’s forge.";
        var g=Goods;
        if((rod?Rods:Blades)==0)return rod?"Help at the pier for your first rod.":"Help Lee for your first blade.";
        ref int count=ref (rod?ref Rods:ref Blades);
        int tier=Math.Max(1,rod?g.Rod:g.Blade);
        if(tier>=3)return "Already at master quality.";
        if(g.Bars<tier || Boards<1)return $"Bring {tier} iron and a board.";
        g.Bars-=tier;Boards--;count++;
        if(rod)g.Rod=tier+1;else g.Blade=tier+1;
        return (rod?"Rod":"Blade")+" forged · tier "+(tier+1);
    }
    internal string CastLine(){
        if(!AtPost("pier",2) && !AtPost("boat",2))return "Cast from a landing.";
        if(Rods<1)return "Help Cherry or Justin for a starter rod.";
        int now=Day*750+Time;
        if(Goods.Cast>=0 && now-Goods.Cast<45)return "Let the shoal settle.";
        Goods.Cast=now;Goods.Fish+=Math.Max(1,Goods.Rod);
        return "Fresh catch for the market.";
    }
}
