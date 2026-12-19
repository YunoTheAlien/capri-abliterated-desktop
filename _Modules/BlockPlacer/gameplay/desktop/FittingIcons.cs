using System.Windows.Controls;
using System.Windows.Media.Media3D;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // One frozen miniature per fitting and finish, shared by slots and comparisons.
    static readonly Dictionary<(string,int),Model3D> fittings=[];
    internal static Viewport3D FittingIcon(string slot,int finish,int size){
        if(!fittings.TryGetValue((slot,finish),out var model)){
            var b=new Batch();
            b.Fitting(slot,finish);
            fittings[(slot,finish)]=model=b.Build().Terrain;
        }
        return Framed(model,size,new(2,2,5));
    }
    sealed partial class Batch
    {
        public void Fitting(string slot,int finish){
            var (body,edge,shade)=finish switch{
                0=>("#B36742","#F7D69B","#653C33"),
                1=>("#94421E","#E49047","#4E2820"),
                2=>("#8995A7","#E4ECF2","#3D4357"),
                3=>("#E89919","#FFE477","#955122"),
                4=>("#1DB9CE","#ACFFFF","#185388"),
                _=>throw new ArgumentOutOfRangeException(nameof(finish))
            };
            const string strap="#583125",stud="#FFCA60",inner="#292334";
            void Plate(double x,double y,double z,double w,double h,double d){
                C(shade,x,y,z,w,h,d);
                C(body,x,y+1,z+.4,w-.8,h-1,d);
                C(edge,x,y+h-1,z+.3,w,1,d+.6);
            }
            void Pin(double x,double y,double z)=>C(stud,x,y,z,1.8,1.8,1.2);
            foreach(int s in new[]{-1,1}){
                switch(slot){
                    case "trail_helm":case "Head":
                        Plate(s*9,0,0,5,14,14);Pin(s*9,8,7.6);
                        C(shade,s*7,4,7,3,7,2);break;
                    case "padded_tunic":case "Body":
                        Plate(s*11,12,0,7,7,13);Plate(s*11,10,0,8,4,14);
                        Pin(s*12,11,7.6);
                        C(edge,s*4,11,6,9,2,2,roll:s*24);break;
                    case "trail_trousers":case "Front legs":case "Hind legs":
                        int h=slot=="Front legs"?16:21;
                        Plate(6*s,0,0,9,h,9);Plate(6*s,3,4,10,6,3);Pin(6*s,5,6);
                        if(slot=="Hind legs"){
                            Plate(s*8,13,-1,13,9,13);
                            C(strap,s*8,15,0,13.4,3,13);Pin(s*9,15,7);
                        }
                        if(slot=="Front legs"){
                            C(edge,s*6,7,5,3,10,2);
                            Plate(s*6,15,0,10,3,10);
                        }
                        break;
                    case "Feet":
                        Plate(s*7,1,1,12,7,14);Plate(s*7,8,-2,10,5,9);
                        C(inner,s*7,13,-2,7,.3,6);Pin(s*7,9,3);
                        for(int toe=-1;toe<=1;toe++){
                            double x=s*7+toe*4;
                            C(shade,x,0,8,3.8,5,6);
                            C(edge,x,1,11,2.7,2.8,3);
                        }
                        break;
                    case "trail_boots":
                        C(strap,s*6,0,2,10,3,16);Plate(s*6,3,0,10,13,10);
                        Plate(s*6,3,6,10,5,9);C(shade,s*6,15,0,11,3,11);
                        C(inner,s*6,18,0,7,.4,7);Pin(s*6,12,5.5);break;
                    case "trail_bracers":case "trail_gloves":
                        Plate(s*6,9,0,10,9,9);C(strap,s*6,10,0,10.5,2,10);Pin(6*s,10,5.4);
                        if(slot=="trail_gloves"){
                            Plate(6*s,3,0,9,6,8);Plate(2*s,4,3,3,6,4);
                            for(int i=-1;i<=1;i++)C(shade,6*s+3*i,Math.Abs(i),1,2.7,5,6);
                        }else Plate(6*s,0,0,8,10,8);
                        break;
                    case "horns":case "wings":case "fox_tail":
                        if(slot=="fox_tail" && s<0)break;
                        for(int i=0;i<6;i++){
                            double x=s*(slot=="fox_tail"?i*3:6+i*2);
                            int width=slot=="wings"?5:slot=="fox_tail"?10-i:8-i;
                            int rise=slot=="wings"?16-i*2:slot=="fox_tail"?8:5;
                            double y=slot=="fox_tail"?i*i*.53:slot=="wings"?i*3:i*4;
                            Plate(x,y,0,width,rise,width);
                            if(slot=="wings")C(edge,x,y+rise,0,5,4,6);
                            if(slot=="fox_tail" && i==5)C(stud,x,y+7,0,4,3,4);
                        }
                        break;
                    case "Collar":case "Neck":
                        C(shade,s*10,0,0,3,6,17);
                        Plate(0,0,s*8,21,6,3);Pin(7*s,2,10);
                        if(slot=="Neck")Plate(0,6,s*6,16,5,3);
                        break;
                    case "Back":case "Harness":case "Saddle":
                        C(strap,s*8,0,0,3,14,4);Pin(8*s,3,2);
                        if(slot=="Back")Plate(s*8,4,0,5,10,17);
                        if(slot=="Saddle")Plate(0,13,s*7,18,6,4);
                        break;
                    case "Pack":
                        Plate(s*10,1,0,6,10,9);Pin(s*11,6,5);break;
                    case "Charm":
                        C(stud,s*4,10,0,2,10,2,roll:-35*s);break;
                    default:throw new ArgumentOutOfRangeException(nameof(slot),slot,"Unknown fitting");
                }
            }
            switch(slot){
                case "trail_helm":case "Head":
                    Plate(0,12,0,22,6,16);Plate(0,18,0,16,3,12);
                    C(edge,0,6,8,3,9,2);C(inner,0,3,-4,15,10,3);
                    if(slot=="Head")Plate(0,2,9,12,4,8);break;
                case "Body":
                    Plate(0,5,0,20,11,19);
                    for(int i=0;i<3;i++)Plate(0,11-i*4,10+i,18-i*4,5,3);
                    foreach(int s in new[]{-1,1}){
                        C(strap,s*7,4,0,3,13,21);Pin(s*7,8,11);
                    }
                    C(stud,0,8,13,4,4,1,roll:45);
                    break;
                case "padded_tunic":
                    for(int i=0;i<3;i++)Plate(0,i*5,0,18+i,6,10+i);
                    C(strap,0,2,0,19,3,11);C(stud,0,1,6,5,5,1);
                    C(inner,0,15,0,11,1,8);C(edge,0,8,7,4,4,1,roll:45);
                    break;
                case "trail_trousers":
                    C(strap,0,17,0,22,5,11);C(stud,0,17,6,6,5,2);break;
                case "Neck":case "Collar":case "Charm":
                    int z=slot=="Charm"?0:10;
                    C(stud,0,-1,z,9,9,3,roll:45);C("#2FAED5",0,1,z+2,5,5,2,roll:45);break;
                case "Back":case "Harness":case "Saddle":
                    Plate(0,11,0,19,4,16);
                    if(slot=="Harness"){C(strap,0,3,2,18,4,3);C(stud,0,2,4,6,6,2);}
                    break;
                case "Pack":
                    Plate(0,0,0,18,18,10);Plate(0,10,5,18,7,4);
                    C(strap,0,2,6,4,15,3);C(stud,0,7,8,5,4,2);break;
            }
        }
    }
}
