using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    internal static bool HasRemains(Tile t)=>t is >=CompySkull and <=WolfTuft or >=StagSkull and <=KiteSkull
        or >=RaccoonSkull and <=MonitorSkull or >=BoarSkull and <=PachySkull;

    static void Remains(Batch b,Tile t){
        const string bone="#E6CDAB",light="#FFF1CA",dark="#4F423B",shade="#AE937B";
        if(t==LamiaScale){
            for(int j=0;j<6;j++){
                double r=9-Math.Abs(j-3)*2.3;
                b.C("#114A40",0,2+j*3,0,2*r,4,6,0,0,12);
                b.C("#51AC82",0,2+j*3,3,1.56*r,3,2);
                b.C(light,-r*.51,2+j*3,3.8,1.54,3,2);
            }
            return;
        }
        if(t==SilkSpool){
            foreach(int end in new[]{2,18})b.C("#925435",0,end,0,15,3,15);
            for(int i=0;i<6;i++)b.C(i%2==0?"#9678BC":"#D6C7EC",0,5+i*2,0,12,2.5,12,0,0,i*13);
            return;
        }
        if(t==CentaurBraid || t==WolfTuft){
            bool braid=t==CentaurBraid;
            for(int i=0;i<7;i++){
                double x=braid?(i%2==0?2:-2):i-3;
                b.C(braid?i%2==0?"#6B3F28":"#A4633C":i%2==0?"#9AB8CA":"#E8F1F1",
                    braid?x:x*1.7,braid?2+i*2.7:4-Math.Abs(x),0,braid?7:3,braid?5:17-Math.Abs(x)*2,6,0,-x*10);
            }
            b.C("#D9A240",0,5,0,12,3,7);return;
        }
        if(t==GolemCore){
            b.C("#493A43",0,2,0,18,17,18);
            b.C("#A46138",0,5,0,20,10,20);
            foreach(int side in new[]{-1,1}){
                b.C("#FFB83B",side*10,6,2,1.6,9,5);
                b.C("#FFB83B",side*3,5,10,2,6,1.6);
            }
            b.C("#FDDB70",0,19,0,9,2,9);return;
        }
        if(t is CerbearHorn or GiantClaw or HarpyPlume or SirenFin){
            for(int j=0;j<9;j++){
                double x=7-j*1.68,y=j*2.6,z=j*.8-3;
                if(t==CerbearHorn)b.C(j>5?light:j%2==0?shade:bone,7-j*j*.22,y,z,10-j,4,10-j);
                else if(t==GiantClaw){
                    b.C(j>6?"#FFB164":"#B74023",x,y,z,12-j,4,10-j);
                    if(j<7)b.C("#DF6930",x-10+j*.65,y,z,9-j,4,8-j);
                }else{
                    double vane=10-Math.Abs(j-4)*1.85;
                    b.C(t==HarpyPlume?j%2==0?"#A94938":"#782C41":"#21AAA4",x,y,z,vane*1.6,3,2.3);
                    b.C(t==HarpyPlume?light:"#69EAD8",x,y,z+1.1,1.9,3,2);
                }
            }
            return;
        }
        var (w,h,d)=t switch{
            TyrantSkull=>(19,14,12),CompySkull=>(12,10,9),RaptorSkull=>(15,11,13),ThreeHornSkull=>(18,11,8),
            ClubTailSkull=>(21,9,7),PlateBackSkull=>(11,10,10),CrestGrazerSkull=>(14,10,11),
            SailBackSkull=>(12,8,17),SkyBeakSkull=>(11,9,15),LongNeckSkull=>(13,13,10),
            MothMouseSkull=>(18,14,4),ProwlerSkull=>(19,12,9),DrakeSkull=>(16,13,12),
            StagSkull=>(13,11,13),GoatSkull=>(14,12,9),PandaSkull=>(17,12,4),
            LynxSkull=>(15,12,6),OtterSkull=>(14,9,7),BellSkull=>(19,14,10),KiteSkull=>(14,10,15),
            RaccoonSkull=>(15,11,7),SkunkSkull=>(13,9,8),BadgerSkull=>(16,9,8),BeaverSkull=>(16,11,5),
            MooseSkull=>(14,13,14),ZebraSkull=>(12,13,15),ElephantSkull=>(21,16,6),
            ToucanSkull=>(13,10,18),OwlSkull=>(17,14,4),PuffinSkull=>(13,11,9),
            BlueJaySkull=>(11,10,9),FlamingoSkull=>(11,9,13),AlligatorSkull=>(18,8,18),MonitorSkull=>(15,9,12),
            BoarSkull=>(15,10,14),WolfSkull=>(13,11,12),LeopardSkull=>(16,12,6),GrizzlySkull=>(19,13,9),
            BisonSkull=>(17,12,13),MammothSkull=>(19,16,6),PachySkull=>(15,10,8),
            _=>throw new ArgumentOutOfRangeException(nameof(t))
        };
        b.C(bone,0,6,-2,w,h,15);b.C(light,0,h+5,-2,w-3,2,12);
        b.C(shade,0,6,4+d*.45,w*.6,3,d);b.C(light,0,9,4+d*.45,w*.56,3,d);
        if(t==PachySkull){
            b.C(light,0,16,-2,12,4,12);
            b.C(bone,0,20,-2,8,2,9);
        }
        foreach(int s in new[]{-1,1}){
            b.C(dark,s*w*.3,10,5,4.6,h*.46,3);
            b.C(dark,s*w*.5,10,1,1,h*.45,4);
            b.C(dark,s*1.46,9,4+d*.93,1.4,1.46,2);
            b.C(light,s*3,t==ProwlerSkull?1:4,d,1.85,t==ProwlerSkull?8:3,2);
            if(t==ThreeHornSkull){b.C(bone,0,8,-8,24,13,4);b.C(light,s*6,15,5,3,8,4);}
            if(t==StagSkull){
                for(int i=0;i<4;i++)b.C(bone,s*(4+i*2),14+i*2,-5-i,3,4,3);
                foreach(int i in new[]{1,3})b.C(light,s*(4+i*2),16+i*2,-4-i,2,5,2);
            }
            if(t is GoatSkull or BellSkull or KiteSkull){
                int curl=t==BellSkull?3:1;
                for(int i=0;i<5;i++)
                    b.C(i==4?light:bone,s*(w*.36+i),14+i*2-(curl*i*i*.21),-3-i*2,4-i*.45,4-i*.36,4);
            }
            if(t==LynxSkull)b.C(light,4*s,2,9,1.6,7,2);
            if(t is LeopardSkull or WolfSkull or GrizzlySkull)b.C(light,s*w*.26,2,4+d*.8,1.6,7,2);
            if(t==BoarSkull)b.C(light,6*s,5,14,2.4,8,3,18,0,-s*28);
            if(t==BisonSkull){
                b.C(shade,10*s,14,-3,6,4,4,0,0,s*15);
                b.C(bone,13*s,17,-2,3,7,3,0,0,s*12);
            }
            if(t==MammothSkull){
                b.C(bone,s*6,5,8,4,5,8,22);
                b.C(light,s*7,2,14,3,3,8);
                b.C(light,s*7,3,19,2,6,3,-23);
            }
            if(t==PachySkull)b.C(shade,s*8,14,-6,3,3,5);
            if(t==MooseSkull){
                b.C(bone,s*9,15,-5,9,5,7);
                for(int i=0;i<3;i++)b.C(light,s*(7+i*3),18+i,-5,2,5,3);
            }
            if(t==ElephantSkull)b.C(light,s*6,3,11,3,5,13);
            if(t==BeaverSkull)b.C(light,s*1.6,3,10,3,6,2);
            if(t is AlligatorSkull or MonitorSkull)
                for(int i=0;i<4;i++)b.C(light,s*w*.24,4,6+d*i*.24,1.4,3,1.4);
            if(t==DrakeSkull)b.C(light,8*s,15,-6,4,7,8);
            if(t==ClubTailSkull)b.C(bone,11*s,11,-3,5,4,7);
        }
        if(t is SkyBeakSkull or CrestGrazerSkull)
            for(int j=0;j<4;j++)b.C(bone,0,13+j*2,-6-j*2,5-j*.4,4,6);
    }
}
