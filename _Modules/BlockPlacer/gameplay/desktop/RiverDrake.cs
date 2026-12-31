using System.Windows.Media.Media3D;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    sealed partial class Batch
    {
        // Two faces share the coat atlas with the cuboid spars. Keep the sheet
        // thin even on the free edge, where a row of boxes would look serrated.
        public void Membrane(string colour,Point3D a,Point3D b,Point3D c,Point3D d){
            hideTexture=true;
            var normal=Vector3D.CrossProduct(b-a,d-a);
            normal.Normalize();
            void Face(Point3D p,Point3D q,Point3D r,Point3D t,Vector3D n){
                string hex=Surface(colour);
                var mesh=Layer(hex,4,0,0,0,out var u0,out var v0,out var u1,out var v1);
                int i=mesh.Positions.Count;
                void Vertex(Point3D v,double u,double w){
                    mesh.Positions.Add((Point3D)(((Vector3D)v+n*.035)/32));
                    mesh.Normals.Add(n);
                    mesh.TextureCoordinates.Add(new(u,w));
                }
                Vertex(p,u0,v1);Vertex(q,u1,v1);Vertex(r,u1,v0);Vertex(t,u0,v0);
                mesh.TriangleIndices.AddRange([i,i+1,i+2,i,i+2,i+3]);
                if(animal!=null)Map(mesh,4,hex,(r-t).Length,(t-p).Length,0);
            }
            Face(a,b,c,d,normal);
            Face(d,c,b,a,-normal);
        }
    }

    sealed partial class Carver
    {
        // Folded river sails hinge at the scapula. The reef form exchanges
        // antlers for branching gills and has a deep fin along the tail.
        public void RiverDrake(){
            string back=night?"#322857":"#11495A",ocean=night?"#475394":"#137279",
                scale=night?"#746FC5":"#31988E",jade=night?"#9476DC":"#54CAB4",
                sandbar=night?"#AFCEEA":"#F7CD84",amber=night?"#C05CB1":"#E2813D",
                fin=night?"#824A95":"#BD5427",tip=night?fire:"#FFE8AB";
            int body=Joint("Spine",-1,0,17,1,b=>{
                b.C(sandbar,0,9,3,13,10,28,-8);
                b.C(ocean,0,12,0,17,13,33,-6);
                b.C(scale,0,11,10,18,15,15,-12);
                b.C(back,0,20,2,14,7,30,-6);
                for(int i=0;i<7;i++)
                    b.C(i%3==0?amber:jade,0,22+i*.56,-14+i*4.5,2.4,7,4.2,-35);
            });
            int neck=Joint("Neck",body,0,21,11,b=>{
                b.C(ocean,0,18,17,12,14,21,-44);
                b.C(back,0,25,19,9,10,18,-36);
                b.C(sandbar,0,16,21,8.8,9,18,-47);
                for(int i=0;i<5;i++){
                    b.C(i==4?amber:scale,0,24+i*2.14,11+i*2.9,3.2,8.6-i*.38,4.2,-33);
                    b.C(sandbar,0,14+i*2.9,18+i*2.42,8-i*.53,4,3.3,-18);
                    foreach(int s in sides)b.C(jade,5.72*s,19+i*2.36,15+i*2.85,1.4,3.9,4.7,-24,s*15);
                }
            });
            int head=Joint("Head",neck,0,33,25,b=>{
                b.C(back,0,29,29,15,11,15,5);
                b.C(ocean,0,32,31,16,9,13,7);
                b.C(scale,0,30,38,12.8,7.6,15,8);
                b.C(ocean,0,29,43,10.2,5.8,8.3,6);
                b.C(jade,0,34,39,6.7,3.8,14,20);
                b.C(back,0,28.6,42,10.7,1.85,10);
                foreach(int s in sides){
                    b.C(scale,7.08*s,29.9,28,4.5,7,10,20,s*12);
                    b.C(ocean,6.15*s,30.7,35,3.3,5.33,9,11,0,-s*17);
                    b.C(ink,s*4.63,32.5,44.75,1.63,1.69,2.83,20,s*12);
                    Eye(b,s,7.81,34.6,34.3,3.36);
                    b.C(jade,s*7.58,38.35,33.8,4.35,2.3,11,15,s*16);
                    for(int j=0;j<3;j++)b.C(j==1?tip:jade,s*9.34,31+j*.51,31-j*2,.54,1.2,1.3);
                    b.C(tip,s*4.45,27.62,41,1.13,2,1.38,-18);
                    DrakeBeam(b,back,s*5.4,38,28,s*3.7,4,-9,5,5);
                    DrakeBeam(b,night?amber:sandbar,s*8.8,42,20,s*3.1,3.6,-9,3.64,3.5);
                    DrakeBeam(b,tip,s*11.8,45.5,11,s*1.75,4.5,-6,2,2);
                    if(night)DrakeBeam(b,tip,s*9,42,19,s*3,8,-1,1.68,2.1);
                }
            });
            Joint("Jaw",head,0,29.4,28,b=>{
                b.C(back,0,27.47,37,11,2.8,18,2);
                b.C(sandbar,0,25.75,36,10.5,3.19,20);
                b.C(sandbar,0,26.6,45,9,2.5,4,-9);
            });
            foreach(int s in sides){
                Joint("Fin"+Side(s),head,s*7,34,28,b=>{
                    int rays=night?5:3;
                    for(int j=0;j<rays;j++){
                        double reach=night?9:5.8,drop=5-j*3.48;
                        DrakeBeam(b,j%2==0?amber:fin,s*7,34,27,s*reach,drop,-12+j*.9,1.56,4.37);
                        DrakeBeam(b,j==0?tip:night?fire:sandbar,s*7.1,35,27,s*(reach+1.5),drop+1,-13+j*.9,1.4,1.3);
                    }
                });
                foreach(bool hind in new[]{true,false}){
                    double z=hind?-10:11,x=8*s;
                    string leg=(hind?"Hind":"Front")+Side(s);
                    int limb=Joint(leg,body,x,18,z,b=>{
                        b.C(ocean,x,9,z,7.6,13,hind?11:8.4,hind?-25:24);
                        b.C(scale,x+1.5*s,10,z,5.9,10.37,hind?10:7.2,hind?-26:21);
                        b.C(back,x,4,z,5,9,5.2,hind?26:-24);
                        b.C(jade,x,3.7,z,5.74,2.44,6.31,hind?15:-15);
                    });
                    Joint("Sole "+leg,limb,x,4,z,b=>{
                        b.C(ocean,x,0,z+1,6.2,4,8);
                        for(int j=-1;j<=1;j++)b.C(tip,x+2*j,0,z+5.39-Math.Abs(j)*.77,1.73,2.13,4.55,9);
                    });
                }
                DragonWing(body,s,DragonShape.River,back,ocean,scale,jade,sandbar,amber,fin,tip,
                    night?"#3F285E":"#782F22",night?"#D378B4":"#F69B4F");
            }
            int parent=body;
            for(int j=0;j<9;j++){
                int n=j;
                double z=-12-j*6,y=17-2.1*j+.247*j*j,x=.11*j*j,w=11-j;
                parent=Joint("Plume "+j,parent,x,y,z,b=>{
                    b.C(ocean,x,y-w*.5,z-3,w,w*.95,8,-18+n*4,0,-n*1.9);
                    b.C(back,x,y+w*.23,z-3,w*.77,w*.41,8,-18+n*4,0,-n*1.9);
                    b.C(night?jade:amber,x,y+w*.4,z-3,1.56,night?7:3.45,5,-33);
                    if(n>=6)foreach(int s in sides)
                        DrakeBeam(b,n==8?tip:amber,x,y,z,s*(n==7?6:3),.72,-10,4,1.6);
                });
            }
        }

        static void DrakeBeam(Batch b,string c,double x,double y,double z,double dx,double dy,double dz,double w,double h){
            double ground=Math.Sqrt(dx*dx+dz*dz);
            double pitch=-Math.Atan2(dy,ground)*180/Math.PI,yaw=Math.Atan2(dx,dz)*180/Math.PI;
            b.C(c,x+dx/2,y+dy/2-h/2,z+dz/2,w,h,Math.Sqrt(ground*ground+dy*dy)+.55,pitch,0,yaw);
        }

        void DragonWing(int body,int s,DragonShape profile,string back,string ocean,string scale,string jade,
                string sandbar,string amber,string fin,string tip,string root,string rim,
                (double D,double R)[]? fingers=null){
            // The elbow reaches behind the shoulder. A thumb hooks forward
            // from the wrist, with the flight fingers opening to the rear.
            var wrist=new Point3D(16*s,38,6);
            void Spar(Batch b,string colour,Point3D a,Point3D end,double w){
                var v=end-a;
                DrakeBeam(b,colour,a.X,a.Y,a.Z,v.X,v.Y,v.Z,w,w);
            }
            int wing=Joint("Wing"+Side(s),body,6*s,23,8,b=>{
                var shoulder=new Point3D(6*s,23,8);
                var elbow=new Point3D(10*s,29,-6);
                // One seam sample exactly at the elbow. Both sides use the
                // spar endpoints so the notch stays open through a stroke.
                const int segments=10,corner=4;
                Point3D Inner(int index,double t){
                    var p=index<=corner
                        ?shoulder+(elbow-shoulder)*((double)index/corner)
                        :elbow+(wrist-elbow)*((double)(index-corner)/(segments-corner));
                    double bow=Math.Sin(Math.PI*index/segments);
                    return p+new Vector3D(-s*1.4*bow*t,0,(-22+5*bow-p.Z)*t);
                }
                for(int u=0;u<segments;u++){
                    int v=u+1;
                    b.Membrane(root,Inner(u,0),Inner(v,0),Inner(v,.5),Inner(u,.5));
                    b.Membrane(fin,Inner(u,.5),Inner(v,.5),Inner(v,.92),Inner(u,.92));
                    b.Membrane(amber,Inner(u,.92),Inner(v,.92),Inner(v,1),Inner(u,1));
                }
                Spar(b,back,shoulder,elbow,4.1);
                Spar(b,ocean,elbow,wrist,3.1);
                Spar(b,jade,elbow+new Vector3D(s,1,0),wrist+new Vector3D(s,1,0),1.17);
                Spar(b,back,elbow,new(11*s,31,-11),2);
                Spar(b,sandbar,wrist,new(17*s,42,8),2.1);
                Spar(b,tip,new(17*s,42,8),new(18*s,43,11),1.1);
            });
            // Measure each finger down and back from the wrist. The third
            // finger is the hinge between the two leaves of the folded fan.
            (double D,double R)[] rays=night
                ? [(-2,56),(12,46),(24,32),(29,18),(31,7),(28,0)]
                : [(-3,54),(11,46),(24,32),(29,15),(28,0)];
            if(profile==DragonShape.Bell)rays=[(-2,41),(9,39),(24,32),(27,18),(23,4)];
            if(profile==DragonShape.Kite)rays=[(-5,65),(10,51),(24,32),(23,20),(25,10),(23,-1)];
            if(fingers!=null)rays=fingers;
            void Fan(Batch b,int first,int last,bool fold){
                var m=Matrix3D.Identity;
                if(fold)m.Rotate(new(new(0,-.6,-.8),-s*CreatureMotion.FoldAngle));
                Point3D Point(int i,double u,double t){
                    var a=rays[i];var c=rays[i+1];
                    double bow=Math.Sin(Math.PI*u);
                    double f=t*(1-(night?.30:.24)*Math.Pow(bow,.78));
                    // Camber across each bay and a slightly upswept leading edge.
                    double d=(a.D+(c.D-a.D)*u)*f;
                    if(i==0)d-=3.7*Math.Sin(f*Math.PI)*(1-u);
                    double r=(a.R+(c.R-a.R)*u)*f;
                    return wrist+m.Transform(new Vector3D(s*bow*f*1.8,-d,-r));
                }
                for(int i=first;i<last;i++){
                    // Narrow colour bands follow the curved trailing edge.
                    for(int j=0;j<10;j++){
                        double u=j/10d,v=(j+1)/10d;
                        void Band(string colour,double start,double end)=>
                            b.Membrane(colour,Point(i,u,start),Point(i,v,start),Point(i,v,end),Point(i,u,end));
                        Band(root,.035,.32);
                        Band(fin,.32,.72);
                        Band(amber,.72,.93);
                        Band(rim,.93,1);
                    }
                }
                for(int i=first+(fold?1:0);i<=last;i++){
                    int k=Math.Min(i,last-1);
                    Point3D At(double t)=>Point(k,i-k,t);
                    double thick=i==0?3.15:i==2?2.16:1.63;
                    for(int j=0;j<4;j++){
                        var a=At(j*.25);var c=At((j+1)*.25);
                        Spar(b,j==0?ocean:back,a,c,thick*(1-j*.17));
                        if(i==0)Spar(b,j==3?jade:scale,a+new Vector3D(0,1.3,0),c+new Vector3D(0,1,0),1.26);
                    }
                    var tipBase=At(1);
                    Spar(b,night?fire:sandbar,tipBase,tipBase+(tipBase-At(.82))*.33,1.12);
                }
            }
            int sail=Joint("Sail"+Side(s),wing,wrist.X,wrist.Y,wrist.Z,b=>Fan(b,0,2,false));
            Joint("Web"+Side(s),sail,wrist.X,wrist.Y,wrist.Z,b=>Fan(b,2,rays.Length-1,true));
        }
    }
}
