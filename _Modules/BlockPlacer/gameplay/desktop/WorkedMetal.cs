using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    internal static int HeatLevel(CraftWork w)=>w.Heat==0?0:w.Heat<2400?1:w.Heat<5500?2:3;
    sealed partial class Batch
    {
        // Faceted stock uses the terrain palette. Coordinates match the station's
        // voxel grid, with smaller bevels visible only in the working view.
        void Facet(string tone,Point3D a,Point3D b,Point3D c,Point3D d){
            var n=Vector3D.CrossProduct(b-a,c-a);
            if(n.LengthSquared<1e-10)return;
            n.Normalize();
            var f=Layer(tone,0,0,0,0,out double u,out double v,out double x,out double y);
            int k=f.Positions.Count;
            foreach(var pt in c==d?new[]{a,b,c}:new[]{a,b,c,d}){
                f.Positions.Add(new(pt.X/32,pt.Y/32,pt.Z/32));f.Normals.Add(n);
            }
            f.TextureCoordinates.Add(new(u,v));f.TextureCoordinates.Add(new(x,v));
            f.TextureCoordinates.Add(new(x,y));
            f.TriangleIndices.AddRange([k,k+1,k+2]);
            if(c!=d){
                f.TextureCoordinates.Add(new(u,y));
                f.TriangleIndices.AddRange([k,k+2,k+3]);
            }
            Solid(f,k,c==d?3:4,tone);
        }
        public void Band(string tone,double x,double y,double z,double inner,double radius,double height,int count=32){
            Point3D Pt(int j,double r,double h)=>new(x+Math.Cos(Math.Tau*j/count)*r,y+h,z+Math.Sin(Math.Tau*j/count)*r);
            for(int i=0;i<count;i++){
                var a=Pt(i,radius,height);var b=Pt(i+1,radius,height);
                Facet(tone,a,Pt(i,inner,height),Pt(i+1,inner,height),b);
                Facet(tone,a,b,Pt(i+1,radius,0),Pt(i,radius,0));
                if(inner>.1)Facet(tone,Pt(i+1,inner,height),Pt(i,inner,height),Pt(i,inner,0),Pt(i+1,inner,0));
            }
        }
        static string HeatTone(CraftWork w,int brightness){
            return (HeatLevel(w),brightness) switch{
                (0,0)=>"#393741",(0,1)=>"#656572",(0,2)=>"#969297",(0,_)=>"#CCC5BC",
                (1,0)=>"#431C20",(1,1)=>"#842B1C",(1,2)=>"#BF4927",(1,_)=>"#ED7942",
                (2,0)=>"#6E231A",(2,1)=>"#BD3818",(2,2)=>"#F77723",(2,_)=>"!FFB43C",
                (_,0)=>"#852318",(_,1)=>"#D64314",(_,2)=>"#FA8424",_=>"!FFDA73"
            };
        }
        // Only the rim changes as a slot is opened. Share frozen blanks across
        // strokes, keeping the variable high spots and filing chips separate.
        static readonly Dictionary<(string body,int slots),Model3D> blanks=[];
        void WheelBlank(CraftWork w){
            bool wood=w.Product==WoodGear;
            string edge=w.Hot?HeatTone(w,2):wood?"#E1A65D":"#B4B1AA";
            string body=w.Hot?HeatTone(w,1):wood?"#C28547":"#969296";
            string dark=w.Hot?HeatTone(w,0):wood?"#6E391F":"#494853";
            int slots=w.Product==GearCasting?GearTeeth:w.Task switch{
                Operation.Cut=>CutSlots(w),Operation.File or Operation.Grind=>GearTeeth,_=>0};
            if(!blanks.TryGetValue((body,slots),out var blank)){
                var b=new Batch();
                b.SteppedRim(slots,body,dark,edge);
                for(int i=0;i<3;i++){
                    b.C(w.Hot?body:wood?"#99572B":"#666470",0,-2.4,0,17.4,2.12,2.4,yaw:i*60);
                    b.C(body,0,-.28,0,16.6,.16,1.1,yaw:i*60);
                }
                b.C(dark,0,-2.7,0,6.3,3,6.3);
                b.C(w.Hot?body:wood?"#575663":"#AE632D",0,.3,0,4.5,.6,4.5);
                b.C(w.Hot?edge:wood?"#B5B2A1":"#F4B549",0,.9,0,1.8,.33,1.8);
                blanks[(body,slots)]=blank=b.Build().Terrain;
            }
            double start=Math.Atan2(w.Sites[0].Z,w.Sites[0].X);
            // Index the saw on a valley, the file and grindstone on a tooth.
            if(w.Task==Operation.Cut){
                for(int i=slots;i<GearTeeth;i++){
                    double a=start+i*Math.Tau/GearTeeth;
                    C(dark,12*Math.Cos(a),0,12*Math.Sin(a),2.9,.04,.14,yaw:-a*180/Math.PI);
                }
                start-=Math.PI/GearTeeth;
            }
            (produce??=[]).Add(new Model3DGroup{Children={blank},
                Transform=new RotateTransform3D(new AxisAngleRotation3D(new(0,1,0),-start*180/Math.PI))});
        }

        // Sample the 64-cell gear study in the plane of the work, joining
        // coplanar runs and emitting only exposed walls along the stair steps.
        void SteppedRim(int slots,string body,string dark,string edge){
            const int n=64;
            const double unit=.45/32,depth=2.65/32;
            var cells=new string?[n,n];
            for(int x=0;x<n;x++)for(int z=0;z<n;z++){
                double u=x-31.5,v=z-31.5,r=Math.Sqrt(u*u+v*v);
                if(r<18 || r>30)continue;
                double t=(Math.Atan2(v,u)+Math.Tau)%Math.Tau*GearTeeth/Math.Tau;
                double tooth=2*Math.Abs(t-Math.Round(t));
                if(r>24 && t<slots && tooth>.62-(r-24)*.048)continue;
                cells[x,z]=r<20?dark:r>=24?edge:body;
            }
            for(int face=0;face<6;face++){
                var normal=sides[face];
                string? Tone(int i,int j){
                    int x=normal.X==0?i:j,z=normal.X==0?j:i;
                    if(cells[x,z]==null)return null;
                    if(face==0)return cells[x,z];
                    if(face==1)return dark;
                    return cells[x+normal.X,z+normal.Z]==null?dark:null;
                }
                for(int j=1;j<n-1;j++)for(int i=1;i<n-1;){
                    string? tone=Tone(i,j);
                    if(tone==null){i++;continue;}
                    int end=i+1;
                    while(end<n-1 && Tone(end,j)==tone)end++;
                    double a=(i-32)*unit,b=(j-32)*unit,length=(end-i)*unit;
                    if(normal.X==0)Quad(tone,face,a,-depth,b,length,depth,unit);
                    else Quad(tone,face,b,-depth,a,unit,depth,length);
                    i=end;
                }
            }
        }

        public void SwordPart(Tile part,CraftWork? w=null){
            bool full=part==IronSword;
            double gap=full && w!=null?w.Left(0)*.72:0;
            double endGap=full && w!=null?w.Left(1)*.96:0;
            if(full || part==IronBlade){
                if(full){
                    C(ironRim,3.1,-1,0,16.4,1,3.5);
                    C("#485869",3,.01,0,15,.1,.5);
                    for(int j=0;j<8;j++)C(ironRim,11.5+j*.48,-1,0,.49,1,3.5-j*.42);
                    C("#EBEFF2",3,.01,-1.55,16,.12,.35);
                }else{
                    C(ironBody,0,-1,0,24,1,5);
                    C(ironRim,0,0,-1.9,24,.1,1.1);
                    C(ironRim,0,0,1.9,24,.1,1.1);
                    for(int j=0;j<7;j++)C(ironBody,12+j*.52,-1,0,.54,1,5-j*.71);
                    C(ironBody,-14,-1,0,4,.9,1.7);
                }
            }
            if(full || part==SwordGuard){
                double x=full?-5-gap:0;
                C("#96602D",x,-2,0,1.9,2.4,full?10:19);
                foreach(int s in new[]{-1,1})C("#E7B763",x+.5,-1.75,s*(full?4.9:9),2,2,1.6);
                C("#E8B962",x,.4,0,2,.4,3);
                if(full)Band(gap==0?"#F9DF98":"#4B3628",x,.8,0,.01,.45,.12,8);
            }
            if(full || part==SwordGrip){
                double x=full?-9-gap:0,len=full?6.5:22;
                C("#5E3724",x,-1.9,0,len,2,full?2:4);
                int wraps=full?7:16;
                for(int i=0;i<wraps;i++){
                    int slot=full || w==null?0:i*w.Sites.Count/wraps;
                    if(!full && w!=null && w.Left(slot)>0)continue;
                    C(i%2==0?"#AE7040":"#8E4D2D",x+len*((i+.5)/wraps-.5),-.1,0,len/wraps*.88,.36,full?2.1:4.2,yaw:12);
                }
            }
            if(full || part==Pommel){
                var x=full?-13-gap-endGap:0;
                Band("#744626",x,-2,0,.01,full?1.6:7,2.3,10);
                Band("#E4AC56",x,.3,0,.01,full?1.25:6,.32,10);
                Band(endGap>0?"#36211F":"#354353",x,.62,0,.01,full?.7:4,.12,10);
                if(full){
                    C(ironBody,-9-gap-endGap*.5,-1.4,0,10+gap+endGap,.8,1.1);
                    if(endGap==0)Band("#9CAFB9",x,.74,0,.01,.4,.12,10);
                }
            }
        }
        // The two arms of the pick taper independently from the punched eye.
        // Keep the striking pads broad until their side has been drawn out.
        public void PickHead(CraftWork? work=null){
            string Tone(int i)=>work!=null?HeatTone(work,i):
                i switch{0=>"#525E72",1=>"#9FAEBD",2=>"#CBD9E6",_=>"#EEF7FE"};
            for(int i=0;i<2;i++){
                int side=i==0?-1:1;
                double drawn=work==null?1:1-work.Left(i)/(double)((work.Required+1-i)/2);
                for(int j=0;j<12;j++){
                    double u=(j+.5)/12;
                    double dx=(7.5+4.6*drawn)/12;
                    double x=side*(2.6+dx*(j+.5));
                    double bend=drawn*Math.Floor(7*u*u);
                    double width=6.5-drawn*(1.3+3.5*u*u);
                    double thick=4.8-drawn*(.3+2.7*u*u);
                    C(Tone(0),x,-thick,bend,dx+.015,thick-.55,width+.1);
                    C(Tone(1),x,-.61,bend,dx+.02,.61,width);
                    C(Tone(j>9 && drawn>.5?3:2),x,0,bend-width*.35,dx+.025,.1,width*.24);
                }
                C(Tone(0),side*2.35,-5,0,1.6,5.1,7);
                C(Tone(1),0,-5,side*2.7,3.2,5.1,1.6);
                C(Tone(2),side*2.3,.11,0,1.5,.24,6.9);
                C(Tone(2),0,.11,side*2.75,3.2,.24,1.4);
            }
        }
        void Billet(CraftWork w){
            if(w.Product==IronPickHead){PickHead(w);return;}
            var rim=HeatTone(w,2);var dark=HeatTone(w,0);var body=HeatTone(w,1);
            if(w.Product==Pommel){
                double r=6+w.Remaining*1.8/w.Required;
                Band(dark,0,-3,0,.01,r,3,10);Band(body,0,-.35,0,.01,r-.4,.36,10);
                Band(rim,0,0,0,r-.8,r-.5,.12,10);return;
            }
            if(w.Product==IronBlade || w.Product==SwordGuard){
                int total=w.Required/w.Sites.Count;
                for(int j=0;j<48;j++){
                    double x=(j+.5)*.5-12;
                    int index=Math.Min(w.Sites.Count-1,j*w.Sites.Count/48);
                    double blend=1-w.Left(index)/(double)(total+(index<w.Required%w.Sites.Count?1:0));
                    double final=w.Product==SwordGuard?1.55+Math.Abs(x)*.05:
                        x<-8?.95:x>7?Math.Max(.15,(12-x)*.49):2.35;
                    double radius=4.4+(final-4.4)*blend;
                    C(body,x,-3,0,.51,3,radius*2);
                    foreach(int s in new[]{-1,1})
                        C(rim,x,0,s*radius*.86,.5,.08,radius*.25);
                    if(blend>.45)C(dark,x,0,0,.5,.09,.4);
                }
                return;
            }
            if(w.Product is CopperWire or Rivets){
                for(int i=0;i<w.Sites.Count;i++){
                    var site=w.Sites[i];
                    if(w.Left(i)>0){
                        C(dark,site.X,-2.4,site.Z,6,2.3,5);
                        C(body,site.X,-.2,site.Z,5.7,.2,4.7);
                    }else if(w.Product==CopperWire){
                        for(int k=0;k<4;k++)Band(k%2==0?rim:body,site.X,-2+k*.52,site.Z,1.9,2.68,.52,22);
                    }else{
                        foreach(int s in new[]{-1,1}){
                            Band(dark,site.X+s*1.45,-2.4,site.Z,.01,.6,1.7,8);
                            Band(rim,site.X+s*1.45,-.7,site.Z,.01,1.25,.7,10);
                        }
                    }
                }
                return;
            }
            double d=w.Product==ChiselBlank?6:16;
            C(dark,0,-2.7,0,27,2.5,d+.6);
            C(body,0,-.3,0,26,.3,d);
            foreach(int sign in new[]{-1,1})C(rim,0,0,sign*(d*.5-.3),25.5,.08,.45);
        }
        public void FinishSurface(CraftWork w){
            if(w.Product is IronSword or FlintPickHead or FlintAxeHead or Hatchet or Tile.Pick || (w.Product is GearCasting or IronPick) && w.Complete)return;
            for(int i=0;i<w.Sites.Count;i++){
                var p=w.Sites[i];bool open=w.Left(i)>0;
                if(w.Hot){
                    double h=ContactHeight(w,i);
                    if(open){
                        Point3D Ridge(int j,double r,double y){
                            double a=j*Math.Tau/15+i;
                            double d=r*(1+.2*Math.Sin(5*a+w.Seed%47)+.09*Math.Sin(7*a));
                            return new(p.X+Math.Cos(a)*d,y,p.Z+Math.Sin(a)*d*.83);
                        }
                        for(int j=0;j<15;j++){
                            double outer=w.Product==IronBlade?1.85:2.72;
                            var a=Ridge(j,1.1,h*.72);var b=Ridge(j+1,1.1,h*.72);
                            Facet(HeatTone(w,j%5==0?1:2),a,b,Ridge(j+1,outer,.01),Ridge(j,outer,.01));
                            Facet(HeatTone(w,3),a,Ridge(j,.01,h),Ridge(j+1,.01,h),b);
                        }
                    }else C(HeatTone(w,0),p.X,.1,p.Z,1.2,.04,.17,yaw:i*17);
                }else if(w.Task==Operation.Rivet){
                    Band("#2C3033",p.X,.2,p.Z,.01,1.7,.15,10);
                    Band(open?"#95623E":"#B9C2C5",p.X,.35,p.Z,.01,open?.82:1.34,open?1:.35,12);
                }else if(w.Task==Operation.Solder){
                    foreach(int s in new[]{-1,1})for(int k=-1;k<=1;k++)
                        C(open?"#C87846":"#E3EEED",p.X+s*2.16,1.85,p.Z+k*1.25,.8,.47,.7);
                    Band(open?"#9C5934":"#BDCACE",p.X,2.1,p.Z,.01,open?.82:1.1,.28,10);
                }else if(w.Task is Operation.Trim or Operation.File or Operation.Grind){
                    if(open && w.Product!=IronChisel)
                        for(int j=0;j<5;j++)C(w.Product==WoodGear?"#E6A263":"#C2B097",
                            p.X+Math.Sin(j*3.1+i),0,p.Z+Math.Cos(j*1.7),.6,.18+j*.13,1.3,yaw:31*j);
                }else if(w.Task!=Operation.Cut){
                    if(open){
                        for(int k=0;k<3;k++)C(k==1?"#543423":"#AB8054",p.X+k*.52-.52,.12,p.Z+.2*k,
                            1.15,.06,.2,yaw:k*28-32);
                    }else Band("#807565",p.X,.1,p.Z,.01,.48,.2,8);
                }
            }
        }
    }
}
