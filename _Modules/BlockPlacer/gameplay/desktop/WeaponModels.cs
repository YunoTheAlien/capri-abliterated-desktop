using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;
using System.Windows.Media.Media3D;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    static readonly Dictionary<(Tile,SwordHilt),Model3D> weapons=[];
    internal static Model3D Weapon(Tile part,SwordHilt hilt=default){
        if(weapons.TryGetValue((part,hilt),out var shape))return shape;
        var b=new Batch();
        if(part==MatterSpewer)b.Spewer();
        else if(part==MatterChamber)b.Chamber(0,0);
        else b.Blade(part,hilt);
        var model=b.Build().Terrain;
        model.Freeze();
        return weapons[(part,hilt)]=model;
    }

    sealed partial class Batch
    {
        const string Gunmetal="#34404E",BlackIron="#1C202B",Pewter="#788998",BrightSteel="#C3D7DF",
            Bronze="#854125",CopperBand="#CA7136",Brass="#F4B862",Core="!55FCF5",Arc="!E1FFFF";

        // Keep the blade parallel. Only the last four miniblocks step in,
        // ending at the original height with the same front-to-back depth.
        public void Blade(Tile blade,SwordHilt hilt){
            bool copper=blade==CopperBlade,rune=blade==RunedBlade,steel=rune || blade==SteelBlade;
            string plane=copper?"#D77842":rune?"#5D619A":steel?"#718698":"#A2B0BD";
            string edge=copper?"#FFD18C":rune?"#ABCFFF":"#ECF7FF";
            string ridge=copper?"#9B4729":rune?"#302B57":steel?"#344459":"#566781";
            string trim=copper?Pewter:rune?"#BC94FF":Brass;
            int top=copper?27:steel?32:29;
            double width=steel?5.5:copper?5:4.5;
            const double depth=1.25;
            C("#49291D",0,-4,0,2.5,9,2.5);
            for(int i=0;i<7;i++){
                C(i%2==0?"#975232":"#693820",0,-3.5+i,0,2.75,.85,2.75);
                if(hilt.Braided)C("#E1A359",i%2==0?-.65:.65,-3.5+i,0,1.3,.85,3);
            }
            C(trim,0,3.5,0,3.5,.5,3.5);
            C(Gunmetal,0,hilt.Heavy?-8:-6,0,hilt.Heavy?5:3.75,hilt.Heavy?4.5:2.5,3.5);
            C(trim,0,-4.5,0,hilt.Heavy?5.25:4,1,3.75);
            if(hilt.Heavy)C(rune?Core:"#2B838E",0,-7.25,0,2,2,4);

            double guard=hilt.Swept?11:8;
            C(BlackIron,0,4.5,0,guard,1.25,3);
            C(trim,0,5.75,0,guard,1,3);
            C(Gunmetal,0,4,0,4,4,3.5);
            C(trim,0,4.5,0,3,3,3.75);
            C(rune?Core:"#2B838E",0,5.25,0,1.5,1.5,4);
            foreach(int s in new[]{-1,1}){
                double x=s*(guard/2+1);
                C(Bronze,x,4.25,0,2,hilt.Swept?4.5:2,3.25);
                C(trim,x,hilt.Swept?8.75:6.25,0,2,1,3.25);
            }
            double shoulder=top-4;
            foreach(int s in new[]{-1,1}){
                C(edge,s*(width/2-.375),6.75,0,.75,shoulder-6.75,depth);
                C(plane,s*(width/4-.125),6.75,0,width/2-1.25,shoulder-6.75,depth);
                C(edge,s*(width/2-1.125),shoulder,0,.75,1.5,depth);
                C(edge,s*.75,top-2.5,0,.5,1.5,depth);
            }
            C(ridge,0,6.75,0,1,shoulder-6.75,depth);
            C(plane,0,shoulder,0,width-3,1.5,depth);
            C(plane,0,top-2.5,0,1,1.5,depth);
            C(edge,0,top-1,0,1,1,depth);
            if(rune){
                C(Core,0,9,0,.5,18,1.33);
                for(int i=0;i<3;i++)C(Arc,0,11+i*6,0,2,.75,1.4);
            }
        }

        // Axis along X, origin on the centre of the glass. The same cartridge
        // is exposed between the rails of the spewer and in the bench preview.
        public void Chamber(double x,double y){
            void Ring(string colour,double at,double radius,double width){
                for(int i=0;i<8;i++){
                    double a=i*Math.PI/4;
                    C(colour,x+at,y+Math.Cos(a)*radius-.44,Math.Sin(a)*radius,
                        width,.88,(radius+.35)*.83,pitch:i*45);
                }
            }
            C("#0DA2AC",x,y-3.7,0,13,7.4,7.4);
            C("#155273",x,y-4.58,0,12.5,9.16,4.18);
            C("#0CBCC3",x,y-2.03,0,12.5,4.06,9.14);
            foreach(int s in new[]{-1,1}){
                C("#086979",x,y-1.91,s*4.58,12,.98,.14);
                C("#5DFAFB",x,y+1.31,s*4.59,12,.52,.19);
                C(Arc,x-2.7,y+1.47,s*4.68,4.8,.22,.11);
                for(int i=0;i<10;i++){
                    double phase=i*.76;
                    C(i%3==0?Arc:Core,x-4.6+i,y-.5+1.04*Math.Sin(phase),s*4.7,
                        1.18,.71,.18,roll:32*Math.Cos(phase));
                }
                C(Arc,x+.4,y-.9,s*4.85,1.76,1.76,.18,roll:45);
                Ring(Gunmetal,6.45*s,5,2.23);
                Ring(CopperBand,5.63*s,5.16,.83);
                Ring(Brass,5.23*s,5.23,.26);
                Ring(Pewter,7.5*s,4.74,.61);
                C(BlackIron,x+7.82*s,y-3.5,0,.36,7,7);
                C(Core,x+8.08*s,y-2,0,.28,4,4);
                for(int i=0;i<8;i++){
                    double a=i*Math.PI/4;
                    C(BrightSteel,x+6.78*s,y+5.51*Math.Cos(a)-.36,5.51*Math.Sin(a),.8,.72,.74,pitch:i*45);
                }
            }
        }
        public void Spewer(){
            Chamber(-11,9);
            C(BlackIron,0,-5,0,4.7,12,4.8,roll:14);
            for(int i=0;i<5;i++)
                C(i%2==0?"#66412B":"#442A22",1.01-i*.37,-4+i*1.52,0,5,1.26,5,roll:14);
            C(Pewter,1,-5.7,0,5.6,1.2,5.44,roll:10);
            C(Gunmetal,1,4,0,8.5,10,9);
            C(BlackIron,1.66,5.1,0,9,7.8,9.43);
            C(CopperBand,5,4.8,0,1.52,8.8,9.7);
            C(Pewter,1,13,0,8.43,1.5,7.6);
            C(Gunmetal,6.37,5.67,0,.92,6.69,7.54);
            C(Pewter,6.9,6.07,0,.38,5.89,6.55);
            C(BlackIron,7.12,6.57,0,.34,4.89,5.65);
            for(int i=0;i<3;i++){
                C(i==2?Bronze:Core,7.31,7.18+i*1.48,0,.24,.63,3.98);
                C(Gunmetal,-1.34+i*2.18,14.43,0,1.01,.36,5.85);
            }
            C(BlackIron,-4.5,.9,0,6.6,.9,1.8);
            C(Gunmetal,-7.2,1.1,0,1.18,2.4,1.8,roll:24);
            C(CopperBand,-3.96,2,0,1,2.6,1.24,roll:-19);
            C(Gunmetal,-21,4.2,0,5.32,9.6,9.23);
            C(BlackIron,-24.4,5.2,0,3.8,7.6,7.8);
            C(CopperBand,-23.8,4.8,0,1.34,8.4,8.55);
            C(Core,-26.44,6.4,0,1.6,5.2,5.2);
            C(Arc,-27,7.35,0,1,3.3,3.3);
            foreach(int s in new[]{-1,1}){
                // Bridge on two levels, leaving a clear window on either side.
                double h=9+s*6.32;
                C(BlackIron,-11,h-.84,0,20,1.68,6.8);
                C(Pewter,-11,h+s*.73-.3,0,15,.62,6.94);
                C(Gunmetal,-11,h+s*.94-.46,0,11,.92,5.5);
                for(int j=0;j<5;j++)
                    C(BlackIron,-15+j*2,h+s*1.44-.15,0,1.12,.32,3.94);
                C(Gunmetal,-1.7,h-s*1.57-1,0,6,2,7.7,roll:-s*33);
                C(Gunmetal,-20,h-s*1.28-1,0,5,2,7.7,roll:s*33);
                C(Gunmetal,-27.5,8+s*4.68,0,8.6,2.24,4.73);
                C(Pewter,-31.85,8.35+s*4.31,0,2.48,1.44,4.12,roll:s*17);
                C(Core,-28.4,8.8+s*3.59,0,6.42,.51,3.12);
                foreach(int face in new[]{-1,1}){
                    C(CopperBand,-26.1,8.04+s*4.7,face*2.44,1.2,2.21,.39);
                    C(BrightSteel,-29.3,8.92+s*4.65,face*2.39,4.2,.41,.19);
                    C(Bronze,-11,8.56+s*6.3,face*3.46,12,.87,.35);
                    C(Brass,-11,8.96+s*6.3,face*3.66,8,.28,.21);
                }
                C(BlackIron,-21,6.22,s*4.63,3.91,5.63,.66);
                for(int i=0;i<3;i++)C(Core,-21,7+i*1.644,s*5,2.45,.84,.42);
                for(int i=0;i<4;i++){
                    C(Pewter,-1+i*1.36,6,s*4.89,.62,5.77,.5,roll:-14);
                    C(Core,-.34+i*1.36,7.56,s*4.78,.44,2.74,.28,roll:-14);
                }
                foreach(int j in new[]{-1,1})C(Brass,5,8.6+j*3,s*4.91,.73,.75,.49);
            }
        }
    }
}
