using System.Windows.Media.Media3D;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // 2399 is the working train; 2397 is the armoured alternative. Both use
    // the same surveyed path. Keep fixed model data shared across every route.
    static readonly int[] yardAxles=[-65,-34,34,65],tipperAxles=[-46,-21,21,46],driveAxles=[-57,-19,19,57];
    static int[] Axles(bool cab,bool big)=>big?driveAxles:cab?yardAxles:tipperAxles;
    static int Radius(bool big)=>big?17:11;
    enum TrainPiece {Switcher,Hopper,Hauler,Tender,Small,Big,Link,Ore,Coal}
    static readonly Dictionary<TrainPiece,Model3D> rollingStock=[];
    static Model3D TrainPart(bool armour,bool cab)=>StockModel(armour?
        (cab?TrainPiece.Hauler:TrainPiece.Tender):(cab?TrainPiece.Switcher:TrainPiece.Hopper));
    static Model3D Wheelset(bool big)=>StockModel(big?TrainPiece.Big:TrainPiece.Small);
    static Model3D Rods()=>StockModel(TrainPiece.Link);
    static Model3D Load(bool armour)=>StockModel(armour?TrainPiece.Coal:TrainPiece.Ore);
    internal static Model3D StandingStock(bool armour,bool cab,bool loaded=false){
        bool big=cab && armour;
        var model=new Model3DGroup();
        model.Children.Add(TrainPart(armour,cab));
        foreach(int x in Axles(cab,big))
            model.Children.Add(new Model3DGroup{Children={Wheelset(big)},
                Transform=new TranslateTransform3D(x/32d,(4+Radius(big))/32d,0)});
        if(big)model.Children.Add(new Model3DGroup{Children={Rods()},
            Transform=new TranslateTransform3D(9/32d,(4+Radius(true))/32d,0)});
        if(!cab && loaded)model.Children.Add(Load(armour));
        model.Freeze();
        return model;
    }
    static Model3D StockModel(TrainPiece kind){
        if(rollingStock.TryGetValue(kind,out var model))return model;
        var b=new Batch();b.RollingStock(kind);
        return rollingStock[kind]=b.Build().Terrain;
    }

    sealed partial class Batch
    {
        const string tar="#282327",iron="#514947",rim="#736761",nickel="#ACA094",
            amber="#C77922",saffron="#F5AC32",rust="#88411F",soot="#373439",
            wine="#842E24",brick="#B74B30",pane="#354349",glint="#61818A",lamp="!FFDC86";

        // Join two clipped rectangles. Changing the top footprint and offset
        // gives the hopper its flare and the cab its raked windscreens.
        void Panel(string paint,double x,double y,double z,double w,double h,double d,
                double cut=2,double expand=0,double flare=0,double lean=0,bool open=false){
            Point3D[] Ring(double cx,double level,double l,double a){
                double k=Math.Min(cut,Math.Min(l,a)*.9);
                return [new(cx-l+k,level,z-a),new(cx+l-k,level,z-a),
                    new(cx+l,level,z-a+k),new(cx+l,level,z+a-k),
                    new(cx+l-k,level,z+a),new(cx-l+k,level,z+a),
                    new(cx-l,level,z+a-k),new(cx-l,level,z-a+k)];
            }
            var lower=Ring(x,y,w/2,d/2);
            var upper=Ring(x+lean,y+h,w/2+expand,d/2+flare);
            for(int i=0;i<8;i++){
                int j=(i+1)%8;
                Facet(paint,lower[i],upper[i],upper[j],lower[j]);
                if(i==0 || i==7)continue;
                Facet(paint,lower[0],lower[i],lower[j],lower[j]);
                if(!open)Facet(paint,upper[0],upper[j],upper[i],upper[i]);
            }
        }

        // Flat-sided turned stock, axis along Z. No intersecting rotated cubes.
        void Drum(string paint,double x,double y,double z,double r,double length,int count=12){
            Point3D At(int i,int s){
                double a=(i+.5)*Math.Tau/count;
                double radius=r/Math.Cos(Math.PI/count);
                return new(x+radius*Math.Cos(a),y+radius*Math.Sin(a),z+s*length/2);
            }
            for(int i=0;i<count;i++){
                var a=At(i,-1);var b=At(i+1,-1);var c=At(i+1,1);var d=At(i,1);
                Facet(paint,a,b,c,d);
                if(i==0 || i==count-1)continue;
                Facet(paint,At(0,1),d,c,c);
                Facet(paint,At(0,-1),b,a,a);
            }
        }

        void TrainWheel(bool big){
            int r=Radius(big),g=Gauge(true);
            Drum(iron,0,0,0,3,g*2);
            for(int s=-1;s<=1;s+=2){
                Drum(tar,0,0,g*s,r,8,16);
                Drum(rim,0,0,(g+4)*s,r-.6,1.8,16);
                Drum(soot,0,0,(g+5)*s,r-2,1.5,16);
                if(big){
                    for(int i=0;i<5;i++)C(rim,0,-1.15,s*(g+6),2*r-4,2.3,1.6,0,i*36);
                    Drum(iron,0,0,s*(g+7),6,2);
                    Drum(nickel,9,0,s*(g+9),3,5);
                }else{
                    Drum(iron,0,0,s*(g+6),6,1.6);
                    C(nickel,0,5,s*(g+7),2,2,1.6);
                }
            }
        }

        void Undercarriage(bool engine,bool big){
            double len=engine?170:118;
            int deck=big?38:26;
            Panel(tar,0,deck-3,0,len-4,6,54,4);
            Panel(iron,0,deck,0,len,6,68,4);
            Panel(rim,0,deck+6,0,len+1,1.8,69,4);
            for(int side=-1;side<=1;side+=2){
                if(!big){
                    double x=engine?49.5:33.5;
                    Panel(soot,side*x,20,0,engine?50:44,5,50);
                    for(int s=-1;s<=1;s+=2){
                        C(iron,side*x,15,32*s,engine?35:29,8,4);
                        C(tar,side*x,16,34*s,11,5,1);
                        for(int i=-1;i<=1;i+=2){
                            double p=side*x+i*(engine?15.5:12.5);
                            C(rim,p,11,s*33,9,12,4);
                            Drum(nickel,p,15,s*35,3.2,2,8);
                            Drum(iron,p,15,s*36,1.85,2,8);
                        }
                    }
                }
                // Both tenders couple at the same height under the raised frames.
                double hitch=big && side<0?26:deck;
                if(hitch<deck)C(soot,-82,hitch,0,10,deck-hitch,16);
                C(tar,side*(len/2+2),hitch-3,0,9,8,12);
                C(rim,side*(len/2+4),hitch+3,0,6,3,14);
                for(int i=-2;i<=2;i++)
                    C(nickel,i*(len/5),deck+2,side*34,1.6,1.6,1);
            }
        }

        void Switcher(){
            // Twin bonnets, a through cab and walkways set back from the sill.
            for(int s=-1;s<=1;s+=2){
                double x=s*53;
                Panel(rust,x,34,0,54,3,47,3);
                Panel(amber,x,37,0,53,24,46,3);
                Panel(saffron,x,61,0,53,5,46,3,-4,-4);
                Panel(rim,s*47,66,0,19,1.8,24);
                C(soot,s*47,67.8,0,13,1.2,17);
                C(soot,s*80,38,0,2,21,35);
                for(int i=0;i<4;i++)C(rim,s*81,39+5*i,0,3,2,36);
                for(int t=-1;t<=1;t+=2){
                    C(iron,s*84,23,t*23,8,11,14);
                    C(tar,s*88,24,t*23,2,9,12);
                    C(lamp,s*89,25,t*23,1,7,9);
                    C(rust,s*36,38,t*23,1,22,.55);
                    C(tar,s*58,42,t*23,28,15,1);
                    for(int i=0;i<3;i++)C(iron,s*58,43+5*i,t*24,26,2,2);
                    foreach(int l in new[]{39,74})C(saffron,s*l,57,t*23,2,2,1.4);
                    // Blunt bent handrails and two exposed side steps.
                    C(saffron,s*38,34,t*32,2,20,2);
                    C(saffron,s*15,34,t*32,2,20,2);
                    C(saffron,s*26.5,53,t*32,24,2,2);
                }
                for(int i=0;i<3;i++){
                    C(iron,0,9+i*8,s*33,22,3,9);
                    C(saffron,0,11+i*8,s*36,22,2,4);
                }
                C(rim,-11,9,s*32,2,20,4);C(rim,11,9,s*32,2,20,4);
            }
            Panel(amber,0,34,0,51,26,54,4);
            Panel(iron,0,60,0,53,3,56,4);
            Panel(pane,0,63,0,52,24,54,3,-5,-1);
            Panel(tar,0,87,0,53,2,60,4);
            Panel(rim,0,89,0,56,6,62,4,-4,-4);
            for(int s=-1;s<=1;s+=2){
                C(iron,s*24,86,0,11,8,14);
                C(lamp,s*30,87,0,2,5,10);
                foreach(int z in new[]{-22,0,22})C(iron,s*23.5,62,z,3,26,3,0,s*12);
                C(rust,0,35,s*27,22,46,2);
                C(amber,0,36,s*28,19,44,2);
                C(tar,0,58,s*29,16,20,1);
                C(pane,0,59,s*30,14,18,1);
                C(nickel,7,52,s*30,2,6,2);
                foreach(int x in new[]{-15,15}){
                    C(iron,x,62,s*26.5,2,25,2);
                    C(glint,x+3,80,s*26.5,5,2,.8);
                }
            }
        }

        void Tipper(){
            Panel(iron,0,34,0,86,5,39);
            // Open hopper: sloping inside faces face into the bin. No painted lid.
            Panel(amber,0,39,0,78,32,38,3,18,11,open:true);
            Panel(saffron,0,70,0,117,6,63,3,0,0,open:true);
            Panel(rust,0,76,0,107,-35,54,3,-17,-10,open:true);
            Panel(iron,0,40,0,76,1,36);
            for(int s=-1;s<=1;s+=2){
                C(saffron,0,75,29*s,111,1,5);
                C(saffron,56*s,75,0,5,1,57);
                C(rim,0,34,23*s,106,4,4);
                for(int t=-1;t<=1;t+=2){
                    C(iron,t*40,35,s*27,5,28,5,0,t*30);
                    Drum(rust,33*t,61,28*s,6,7);
                    Drum(saffron,33*t,61,32*s,4.6,3);
                    Drum(rim,33*t,61,34*s,2.4,2);
                    C(saffron,29*t,34,33*s,2,12,2);
                    C(nickel,55*t,34,s*27,2,9,2);
                }
                C(saffron,0,45,33*s,59,2,2);
                for(int x=-2;x<=2;x++){
                    C(rust,17*x,43,s*25.8,1,27,1,s*19);
                    C(amber,17*x,71,s*31.6,1,4,1);
                }
                C(iron,-55,16,s*31,2,17,3);
                C(iron,-42,16,s*31,2,17,3);
                for(int i=0;i<3;i++)C(saffron,-48.5,16+i*7,s*33,15,2,5);
            }
        }

        void CoalBox(){
            Panel(tar,0,34,0,114,4,61);
            Panel(wine,0,38,0,111,32,58,5);
            Panel(soot,0,70,0,114,7,60,4,-3,-2);
            for(int s=-1;s<=1;s+=2){
                for(int i=-1;i<=1;i++){
                    Panel(brick,35*i,40,s*29,32,27,3,1);
                    for(int t=-1;t<=1;t+=2)
                        C(bronze,35*i+12*t,62,s*31,2,2,2);
                }
                C(iron,0,69,29*s,100,2,4);
                C("!FF6824",-56,44,s*22,3,5,6);
            }
        }

        void Stones(bool coal){
            string[] rock=coal?[tar,soot,iron]:["#827770","#9C896C","#685956","#BDA383"];
            Panel(coal?tar:iron,0,62,0,88,11,43,4,5,3);
            for(int i=-3;i<=3;i++)
                for(int j=-1;j<=1;j++){
                    int k=(i+3)*3+j+1;
                    double h=15-1.6*Math.Abs(i)-4*Math.Abs(j)+(k*k+5*k)%7;
                    double x=i*13+k*11%5-2,z=j*14+k*7%5-2;
                    double w=13+k*5%7,d=14+k*3%5;
                    string paint=rock[(k*7+k/4)%rock.Length];
                    Panel(paint,x,71,z,w,h*.46,d,3,1,1);
                    Panel(paint,x,71+h*.46,z,w+2,h*.54,d+2,4,-3-k%3,-3-k%4,k%7-3);
                }
        }

        void Armoured(){
            Panel(wine,0,45,0,163,17,56,4);
            Panel(soot,19,62,0,116,14,48,5);
            Panel(iron,19,76,0,116,9,48,5,-8,-10);
            Panel(tar,44,85,0,18,8,17);
            Panel(bronze,44,93,0,21,4,20);
            Panel(tar,-53,60,0,53,31,59);
            Panel(iron,-53,91,0,63,7,67,4,-8,-6);
            Panel(wine,-53,98,0,36,3,44);
            // Slotted pilot: a few large ribs lean back into the buffer beam.
            Panel(wine,80,7,0,18,29,69,2,-3,-3,-9);
            for(int i=-3;i<=3;i++)
                C(brick,88,7,i*9,4,30,3,0,22);
            C(iron,81,36,0,11,11,65);
            C(tar,81,56,0,11,18,18);
            C(lamp,87,59,0,2,12,12);
            for(int s=-1;s<=1;s+=2){
                C(lamp,87,37,s*22,2,8,9);
                C(brick,-53,49,s*29,48,40,2);
                for(int i=-1;i<=2;i++){
                    C(i%2==0?brick:wine,9+i*27,47,s*28,26,13,2);
                    for(int t=-1;t<=1;t+=2)
                        C(bronze,9+i*27+t*10,56,s*29,1.6,1.6,1.4);
                }
                C(tar,-53,66,s*30,37,21,2);
                foreach(int i in new[]{-1,1}){
                    C("!FFAE49",-53+i*9,68,s*31,15,17,1);
                    C(wine,-53+i*9,75,s*32,15,2,1.5);
                }
                C(rim,-53,87,s*31,43,3,6);
                C(soot,-53,64,s*31,39,2,4);
                foreach(int x in driveAxles){
                    C(soot,x,39,33*s,25,6,9);
                    for(int i=-1;i<=1;i+=2){
                        C(iron,x+14*i,30,33*s,6,15,9,0,i*35);
                        C(bronze,x+9*i,41,38*s,2,2,1.5);
                    }
                }
                foreach(int x in new[]{-10,52}){
                    C(bronze,x,53,25*s,6,24,5);
                    C(saffron,x,76,19*s,6,3,14,s*39);
                    C(bronze,x,84,0,6,3,30);
                    C(nickel,x,70,s*28,2,2,2);
                }
                C(tar,20,64,25*s,35,13,3);
                for(int x=6;x<36;x+=6)C(rim,x,65,s*27,2,11,2);
                foreach(int x in new[]{-29,-17})C(nickel,x,44,32*s,2,39,2);
                for(int i=0;i<5;i++)C(rim,-23,45+8*i,33*s,13,2,2);
            }
        }

        public void RollingStock(TrainPiece kind){
            hideTexture=true;
            switch(kind){
                case TrainPiece.Big:case TrainPiece.Small:TrainWheel(kind==TrainPiece.Big);break;
                case TrainPiece.Ore:case TrainPiece.Coal:Stones(kind==TrainPiece.Coal);break;
                case TrainPiece.Link:
                    for(int s=-1;s<=1;s+=2){
                        C(bronze,0,-2,s*36,116,4,3);
                        foreach(int x in driveAxles){
                            C(saffron,x,-4,s*36,8,8,4);
                            Drum(nickel,x,0,s*39,2,3,8);
                        }
                    }
                    break;
                case TrainPiece.Switcher:Undercarriage(true,false);Switcher();break;
                case TrainPiece.Hauler:Undercarriage(true,true);Armoured();break;
                case TrainPiece.Hopper:Undercarriage(false,false);Tipper();break;
                case TrainPiece.Tender:Undercarriage(false,false);CoalBox();break;
            }
        }
    }
}
