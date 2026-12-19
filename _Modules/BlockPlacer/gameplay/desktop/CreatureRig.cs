using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Species;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    delegate int MakeBone(string name,int parent,double x,double y,double z,Action<Batch> draw);
    static void Sculpt(Species kind,bool basin,MakeBone joint,TameLook look=default){
        var rig=new Carver(kind,basin,joint);
        switch(kind){
            case Tyrannosaur:case SailBack:rig.Tyrant();break;
            case LongNeck:rig.Sauropod();break;
            case Fox:case Rabbit:case Ferret:case Squirrel:case MothMouse:rig.Glimmer();break;
            case Chicken:case Duck:case SkyBeak:rig.Wader();break;
            case Crab:case GiantCrab:rig.Tide();break;
            case ThreeHorn:case PlateBack:case ClubTail:rig.Grazer();break;
            case Cerbear:case Prowler:rig.Stalker();break;
            case Drake:rig.RiverDrake();break;
            case Cinderbell:case Ribbonkite:rig.RidgeDragon(ShapeOf(kind));break;
            case Siren:case Golem:rig.Upright(look);break;
            case Compy:case CrestRunner:case CrestGrazer:rig.Strider();break;
            default:throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }

    sealed partial class Carver(Species species,bool crystal,MakeBone bone)
    {
        readonly Species k=species;
        readonly bool night=crystal;
        readonly MakeBone Joint=bone;
        static readonly int[] sides=[-1,1];
        const string ink="#201C29",ivory="#FFE4B2",clay="#B9794E",sand="#E4AC67";
        string dark=>night?"#192042":"#352732";
        string belly=>night?"#89CABF":"#E3BF8A";
        string fire=>night?k is Rabbit or Harpy or LongNeck or Compy or Golem or Squirrel?"!FFC971":"!50F8EB":"#FFA633";
        string stripe=>night?"#3A7EAD":"#905536";
        string light=>night?"#81C0DE":"#D58B45";
        static string Side(int s)=>s<0?" L":" R";

        void Eye(Batch b,int s,double x,double y,double z,double size){
            b.C(dark,s*x,y-.2*size,z,size*1.25,size*1.17,size*1.49);
            b.C(fire,s*(x+.18*size),y,z+.24*size,size,size*.85,size*1.05);
            b.C(ink,s*(x+.52*size),y,z+.55*size,size*.49,size*.8,size*.44);
            b.C("#FFFAEA",s*(x+.67*size),y+.59*size,z+.72*size,.3*size,.26*size,.3*size);
        }
        void Paw(int root,string part,int s,double x,double y,double z,double width,string hide,bool claw=false){
            int limb=Joint(part+Side(s),root,s*x,y,z,b=>{
                b.C(hide,s*x,y*.43,z,width,y*.71,width*1.28);
                b.C(dark,s*x,y*.2,z-.55,width*.77,y*.39,width*.82);
                b.C(hide,s*x,1,z,width*.66,y*.36,width*.7);
            });
            Joint("Sole "+part+Side(s),limb,s*x,2,z+(part=="Hind"?-1:1)*width*.31,b=>{
                b.C(dark,s*x,.11,z+width*.21,width*1.02,2.44,width*1.23);
                for(int i=-1;i<=1;i++)
                    b.C(claw?ivory:belly,s*x+i*width*.31,0,z+width*.81,width*.22,1.36,claw?2.4:1.1);
            });
        }
        // One pivot per segment. A club, fan, fin or natural taper grows from the last bone.
        void Tail(int root,double baseY,double rootZ,double width,double pitch,string skin,int count){
            int parent=root;
            for(int j=0;j<count;j++){
                int n=j;
                double thick=width*(1-.74*j/count),z=rootZ-j*6,y=baseY+pitch*j;
                parent=Joint("Plume "+n,parent,0,y,z,b=>{
                    b.C(skin,0,y-thick*.52,z-3,thick,thick,6.7);
                    b.C(n%2==0?dark:stripe,0,y+thick*.43,z-3,thick*.78,1.18,6.5);
                    if(night || k==Drake)foreach(int s in sides)
                        b.C(n%3==0?fire:light,s*thick*.48,y,z-3,.82,1.25,4.8);
                    if(n==count-1 && k==ClubTail){
                        b.C(dark,0,y-2.6,z-5,11,6,9);
                        foreach(int s in sides)b.C(light,s*4,y-1.5,z-5,6,5,7);
                    }
                    if(k==PlateBack && n>=count-2)
                        foreach(int s in sides)b.C(night?fire:ivory,s*4.2,y+1,z-4,2,2.7,10,19,0,-s*56);
                    if(n>=count-2 && k is CrestRunner or Compy or Prowler or Drake or Siren){
                        foreach(int s in sides)for(int i=0;i<3;i++){
                            const double reach=1.2;
                            b.C(i==2 && night?fire:light,s*(thick*.37+reach*i),y+i*.6,z-3-i*1.8,
                                2,1.9-i*.32,5.4);
                        }
                    }
                });
            }
        }
        void Wing(int root,int s,double x,double y,double z,int feathers,string skin){
            Joint("Wing"+Side(s),root,s*x,y,z,b=>{
                b.C(dark,s*(x+1),y-5,z-1,4,6,6);
                for(int j=0;j<feathers;j++){
                    double span=x+j*1.32;
                    // Fold the outer feathers up on short birds and mammals.
                    // Leave clearance for the arm swing on feathered runners.
                    double fall=j*Math.Min(1.45,Math.Max(0,y-8)/Math.Max(1,feathers-1)*.60);
                    b.C(j%2==0?skin:stripe,s*span,y-5-fall,z-1-j*1.8,3,6+j*.94,6.4);
                    b.C(light,s*(span+.4),y-1-fall*(.55/1.45),z-j*1.8,2.65,2.15,5);
                    b.C(night || j==feathers-1?fire:belly,s*span,y-6-fall,z-2-j*1.8,2.8,1.4,4.6);
                }
            });
        }
    }
}
