using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    sealed partial class Batch
    {
        // 3270, second silhouette. Keep the original icon projection, but
        // extend the bases into the bed so none of the stems float.
        public void SeaCucumbers(int x,int y,int z,bool portrait=false){
            var tones=PlantRamp("plant-glowing-sea-cucumber");
            void Stem(double a,double b,double c,int h){
                void Box(string tint,double u,double v,double w,double width,double height,double depth){
                    if(portrait)C(tint,u,v,w,width,height,depth);
                    else Part(x,y,z,tint[0]=='!'?"opaque"+tint:tint,16+u-width/2,v,16+w-depth/2,width,height,depth);
                }
                Box(tones[2],a,portrait?b:0,c,5,portrait?h:h+b,5);
                Box(tones[5],a+.7,b+2,c+.9,3.8,h-1,3.9);
                Box(tones[6],a+1,b+h+1,c+1,2,2,2);
            }
            Stem(-7,3,0,13);Stem(0,2,-4,22);Stem(5,0,3,12);Stem(-2,0,6,7);
        }
    }
    // Shared meshes for the hotbar, pack, crafting and wildlife panels.
    static void Provision(Batch b,Tile item){
        if(item==GlowingSeaCucumber){
            b.SeaCucumbers(0,0,0,true);
            return;
        }
        if(item==StarShard){
            b.CaveDetail(StarShard,0,0,0);
            return;
        }
        if(item is Perch or Trout or SilverEel){
            bool eel=item==SilverEel;
            var (back,flank,fin)=item switch{
                Perch=>("#496035","#A6B847","#E57C28"),
                Trout=>("#465F6C","#DD796D","#B56F59"),
                _=>("#484E74","#84AFCB","#8EE6D6")
            };
            for(int i=0;i<8;i++){
                int h=eel?6-i/3:12-Math.Abs(i-3)*2;
                int y=eel?11+(int)(4*Math.Sin(i*.98)):13-h/2;
                int x=10-i*3;
                b.C("#F0DBB4",x,y,0,3.06,h,5);
                b.C(flank,x,y+1,.03,3.1,h-1,5.6);
                b.C(back,x,y+h-2,0,3.15,3,5.8);
                if(i==1){b.C("#151928",x,y+h-3,3.1,2.9,3,.9);b.C("#FFFFFF",x+.5,y+h-2,3.65,1,1,.4);}
                if(i is 3 or 5 && !eel)b.C(back,x,y+h-6,2.96,1.4,3,.5);
                if(i==7){b.C(fin,x-2,y-2,0,4,h+5,2);b.C(fin,x-4,y+h+2,0,2,3,2);}
            }
            if(!eel){b.C(fin,-2,19,0,7,4,2);b.C(fin,1,6,3,4,4,2);}
            return;
        }
        if(item==PrimeMeat){
            b.C("#92342E",0,4,0,23,6,14);b.C("#BC4936",0,7,0,19,6,19);
            b.C("#FFD9A9",0,13,0,20,2,18);b.C("#E35D50",0,15,0,16,1,14);
            b.C("#FD9990",1,16,1,3,1,12);b.C("#FFEBD5",-4,16,-3,5,1,5);
            b.C("#A9372A",-4,17,-3,2,.5,2);
            return;
        }
        if(item==Carrot){
            for(int i=0;i<5;i++){
                b.C(i%2==0?"#D85A13":"#EE7615",-8+3*i,2+3*i,0,4+i*1.5,5,4+i*1.5);
                b.C("#FFA329",-8+3*i,5+3*i,2+i*.8,3+i,1.7,1);
            }
            b.C("#52942F",5,19,0,4,9,4);b.C("#8ACB37",10,20,-2,6,4,4);
            return;
        }
        if(item==Potato){
            b.C("#9A5A27",0,4,0,16,4,13);b.C("#BE7731",0,7,0,22,9,15);
            b.C("#D89847",1,11,0,20,6,16);b.C("#F2BA60",1,17,0,15,3,12);
            b.C("#8B542C",6,19,2,2,1.5,2);b.C("#8B542C",-5,12,8,2,2,1);
            return;
        }
        if(AnimalFood.Grind.TryGetValue(item,out var source)){
            string glow="!"+Wildlife.Crystals[source].Colour;
            b.C("#475561",0,2,0,14,3,14);
            b.C("#9CCED9",0,5,0,16,12,16);
            b.C(glow,0,6,.2,15,9,16.3);b.C(glow,.2,6,0,16.3,9,15);
            b.C("#577888",0,17,0,9,3,9);b.C("#DF9E4C",0,20,0,11,3,11);
            b.C("#85532C",0,23,0,9,2,9);b.C("#E5B466",0,25,0,9,1,9);
            for(int i=0;i<(item==SoulSpice?1:item==BrightSpice?2:3);i++)
                b.C("#E59A40",0,6+3*i,0,17,1.3,17);
            b.C("#E3FFFF",-4,11,8.7,2,5,.6);
            return;
        }
        if(AnimalFood.Feeds.TryGetValue(item,out var feed)){
            var (shadow,light)=feed.Diet switch{
                Diet.Greens=>("#4D8623","#ABDA47"),Diet.Meat=>("#B33F28","#FC8153"),_=>("#267D9C","#70DFE1")
            };
            b.C("#683621",0,2,0,16,4,16);b.C("#915428",0,6,0,20,6,20);
            b.C("#D59749",0,11,0,22,2,22);b.C("#562916",0,13,0,20,1,20);
            for(int i=0;i<feed.Size;i++)
                b.C("#FFCE6B",(i-(feed.Size-1)*.5)*5,5,10,3,6,1.4);
            for(int i=0;i<9;i++){
                if(feed.Size==1 && i%2==0)continue;
                int h=(i==4?5:1)+feed.Size*2+(i*5)%3;
                b.C(shadow,i%3*6-6,14,i/3*6-6,5,h,5);
                b.C(light,i%3*6-6,14+h,i/3*6-6,4,1.5,4);
            }
            return;
        }
        string ribbon=item switch{
            WildTreat=>"#90C34C",DinoTreat=>"#FF7C30",RiverTreat=>"#50CBE6",_=>throw new ArgumentOutOfRangeException(nameof(item))
        };
        // A wrapped pair distinguishes breeding food from single feeding bowls.
        foreach(int side in new[]{-1,1}){
            int x=side*6;
            b.C("#7A3417",x,3,0,10,14,14);b.C("#DF963E",x,6,0,11,12,13);
            b.C("#FFC761",x,18,0,8,3,10);b.C(ribbon,x,4,0,4,18,15);
            b.C("#FFF1A0",x,11,8,5,3,1);
        }
        b.C(ribbon,0,8,0,24,3,16);b.C("#FFF1A0",0,21,0,6,4,6);
    }
}
