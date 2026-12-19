namespace BlockPlacer.Workshop;

internal sealed partial class KyotoKitchen
{
    // Refit the review grid without renumbering the original
    // fixtures. Rows 5 and 6 fill the space released by the north wing.
    static void WidenHalls(Dictionary<int,Site> map){
        for(int row=5;row<=6;row++)for(int col=21;col<=31;col++){
            int k=row*100+col;
            map.Add(k,new(k,col<26?"wood-planks":"floor-steel-tile","",0,0,0,
                ["",col==31?"apartment-outer":"","",""]));
        }
        for(int row=10;row<=15;row++){
            int east=row*100+30;
            map.Add(east+1,new(east+1,"floor-steel-tile","",0,0,0,
                [row==10?"apartment-outer":"",map[east].Edges[1],"",""]));
            map[east].Edges[1]="";
        }
        // Leave a one-tile eave allowance beside the animal pen.
        for(int k=821;k<=825;k++)map.Remove(k);
        for(int k=1526;k<=1531;k++)map.Remove(k);
        Move(1230,1031);
        Move(1226,1030);
        foreach(int k in new[]{920,1020,1125})map[k].Edges[1]="";
        map[1126].Edges[3]="";
        for(int k=1121;k<=1125;k++){
            map[k].Edges[0]="";
            map[k]=map[k] with{Finish="wood-planks"};
        }
        for(int k=1718;k<=1720;k++)map[k].Edges[0]="";
        map[1718].Edges[2]="";
        map[1819].Edges[3]="";
        map.Add(1818,new(1818,"floor-wood-floor","",0,0,0,["","","","deck-railing"]));
        // Continue the study one bay west. Keep the reading group together.
        for(int row=211;row<=217;row++){
            int west=row*100+15;
            map[west]=map[west] with{Kind="",W=0,D=0};
            map[west].Edges[3]="apartment-outer";
            foreach(int k in Enumerable.Range(west+1,4))if(map[k].Kind!="")Move(k,k-1);
        }
        Move(21723,21725);
        Move(11717,11715);
        Move(11721,11716);
        Move(11521,11616);
        void Move(int from,int to){
            var a=map[from];
            map[to]=map[to] with{Kind=a.Kind,W=a.W,D=a.D,Turn=a.Turn};
            map[from]=a with{Kind="",W=0,D=0,Turn=0};
        }
    }
    static bool ThroughOpening(Site s)=>s.Key is >=1618 and <=1620 or >=11720 and <=11722 or >=21722 and <=21724;
    void HallBeams(int level){
        var (dx,_,dz)=Offset(level);
        // One lintel spans all three bays. Only the outer jambs remain.
        Anchor("wall-hall-header",level==0?4000:(level==1?14000:13000)-dx,0,level==0?10000:8000-dz);
        B(64,2390,-53,2872,340,106,dark);
        B(74,2350,-42,2852,40,84,cedar);
        if(level!=0)return;
        Anchor("wall-crosshall",12000,0,2000);
        B(-57,2400,64,114,330,2872,dark);
        B(-46,2360,72,92,40,2856,cedar);
        Anchor("wall-crosshall",7000,0,2000);
        B(-57,2400,64,114,330,2872,dark);
        B(-46,2360,72,92,40,2856,cedar);
    }
    internal static bool HomeAisle(int level,int x,int z){
        var (dx,_,dz)=Offset(level);
        x+=dx/1000;z+=dz/1000;
        return level switch{
            0=>x is >=4 and <7 && z>=2 || z is >=2 and <5 && x>=4 || z is >=5 and <8 && x>=12,
            1=>x is >=14 and <17 && z>=5 || x is >=12 and <15 && z>=2,
            2=>x is >=10 and <16 && z>=5 || x is >=9 and <12 && z is >=2 and <5,
            _=>false};
    }
}
