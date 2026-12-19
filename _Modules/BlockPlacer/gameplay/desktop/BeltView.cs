using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // Only the machinery is drawn in the world. Cargo lives in Storage.
    sealed class BeltVisual
    {
        const double radius=32*Valley.BeltLine.Radius,width=64*Valley.BeltLine.HalfWidth;
        readonly double run;
        readonly AxisAngleRotation3D spin=new(new(0,0,1),0);
        readonly List<MatrixTransform3D> seams=[];
        public readonly ModelVisual3D Root=new();
        public readonly bool Closed;
        public BeltVisual(Valley.Belt belt,bool closed){
            Closed=closed;
            var start=belt.Start;
            run=belt.Length*32;
            var pose=new Transform3DGroup();
            if(belt.Vertical)pose.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new(0,0,1),90)));
            pose.Children.Add(new TranslateTransform3D(start.X+.5,start.Y+.5,start.Z+.5));
            Root.Transform=pose;
            var rim=new Batch();
            foreach(int side in new[]{-1,1}){
                double y=side*radius;
                rim.C("#382928",run/2,y-1,0,run,2,width);
                foreach(int z in new[]{-1,1}){
                    rim.C("#A36940",run/2,y-.75,z*width/2,run,1.5,.7);
                    rim.C("#72432C",run/2,y-1.08,z*(width/2-1),run,2.16,1.8);
                }
                double x=side<0?0:run;
                for(int i=-5;i<=5;i++){
                    double angle=i*Math.PI/10;
                    rim.C("#382626",x+side*radius*Math.Cos(angle),side*radius*Math.Sin(angle)-1,0,3.5,2,width,0,i*18+90);
                }
            }
            if(closed && run>32){
                // Leave both end pulleys exposed for deposits and collection.
                double length=run-32;
                rim.C("#69402C",run/2,-11,0,length,22,width+1);
                foreach(int side in new[]{-1,1}){
                    for(int slat=0;slat<3;slat++)
                        rim.C(slat==1?"#875233":"#995C33",run/2,slat*6-9,side*13,length,5.6,1.3);
                    rim.C("#46404A",run/2,side*10-1.6,0,length,3.2,width+4);
                }
                for(int j=0;j<belt.Length;j++){
                    double x=16+j*32;
                    rim.C("#454452",x,-12,0,3,24,width+5);
                    foreach(int h in new[]{-8,8})rim.C("#D9A454",x,h-1,0,2,2,width+6);
                }
            }
            Root.Content=rim.Build().Terrain;
            var wheel=new Batch();
            for(int i=0;i<8;i++){
                double angle=i*Math.PI/4;
                wheel.C("#484650",0,-9,0,7,18,width+.5,0,45*i);
                wheel.C("#89858A",0,-8,0,6,16,width+1,0,45*i);
                wheel.C("#392F32",0,-6,0,5,12,width+2,0,45*i);
                wheel.C("#CE8A42",0,-3.5,0,3,7,width+3,0,45*i);
                wheel.C("#E4B66C",6.8*Math.Cos(angle),6.8*Math.Sin(angle)-.65,0,1.3,1.3,width+2);
            }
            var drum=wheel.Build().Terrain;
            foreach(double x in new[]{0,run/32}){
                var motion=new Transform3DGroup();
                motion.Children.Add(new RotateTransform3D(spin));
                motion.Children.Add(new TranslateTransform3D(x,0,0));
                Root.Children.Add(new ModelVisual3D{Content=drum,Transform=motion});
            }
            var clip=new Batch();
            clip.C("#98613D",0,-1.3,0,2.6,2.6,width+1);
            foreach(int z in new[]{-1,1})clip.C("#FFD487",0,-1.55,z*10,1.5,3.1,1.7);
            var clasp=clip.Build().Terrain;
            for(int i=0;i<=belt.Length;i++){
                var position=new MatrixTransform3D();
                seams.Add(position);
                Root.Children.Add(new ModelVisual3D{Content=clasp,Transform=position});
            }
        }
        public void Turn(double turns){
            spin.Angle=turns*360;
            for(int i=0;i<seams.Count;i++){
                double s=((turns+i+seams.Count)%seams.Count)*64;
                bool back=s>=run+32;
                if(back)s-=run+32;
                double angle=Math.Max(0,s-run)/radius;
                double x=Math.Min(s,run)+radius*Math.Sin(angle),y=-radius*Math.Cos(angle);
                var m=Matrix3D.Identity;
                m.Rotate(new(new(0,0,1),angle*180/Math.PI+(back?180:0)));
                m.Translate(new((back?run-x:x)/32,(back?-y:y)/32,0));
                seams[i].Matrix=m;
            }
        }
    }
    readonly Dictionary<Valley.Belt,BeltVisual> driveBelts=[];
    void ShowBelts(){
        if(driveBelts.Count==0 && !land.HasBelts)return;
        foreach(var (belt,model) in driveBelts.ToArray()){
            if(land.Pulley(belt.Start)==belt && model.Closed==land.Line(belt).Closed && land.BeltClear(belt) &&
                (machinery.ContainsKey(belt.Start) || machinery.ContainsKey(belt.End)))continue;
            View.Children.Remove(model.Root);driveBelts.Remove(belt);
        }
        foreach(var belt in land.Belts){
            if(!driveBelts.TryGetValue(belt,out var model)){
                if(!machinery.ContainsKey(belt.Start) && !machinery.ContainsKey(belt.End) || !land.BeltClear(belt))continue;
                driveBelts[belt]=model=new(belt,land.Line(belt).Closed);
                View.Children.Insert(2,model.Root);
            }
            model.Turn(land.ShaftTurns(belt.Start));
        }
    }
}
