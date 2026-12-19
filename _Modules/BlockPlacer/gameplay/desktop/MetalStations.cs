using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // A working grinder keeps the stationary frame in its chunk. Only that
    // wheel moves into the close camera, so other grinders stay assembled.
    Cell? spinningAt;
    internal void SpinAt(Cell? position,ExplorerState player){
        if(position==spinningAt)return;
        if(spinningAt is Cell old)invalid.Add(old.Region);
        spinningAt=position;
        if(position is Cell active)invalid.Add(active.Region);
        Look(player);
    }

    // Turn the left-hand rest toward the player. The axle now runs along X.
    static Model3D GrinderPart(string name){
        var pose=Matrix3D.Identity;
        pose.Rotate(new Quaternion(new Vector3D(0,1,0),90));
        pose.Translate(new(0,0,1));
        var part=new Model3DGroup{Children={stock.Value[name]},Transform=new MatrixTransform3D(pose)};
        part.Freeze();return part;
    }
    static readonly Lazy<Model3D> frameModel=new(()=>GrinderPart("mill_stand"));
    static readonly Lazy<Model3D> wheelModel=new(()=>GrinderPart("mill_rotor"));
    internal static Model3D StoneWheel=>wheelModel.Value;

    sealed partial class Batch
    {
        public void Grinder(int x,int y,int z,bool moving){
            var station=new Model3DGroup{Children={frameModel.Value},Transform=new TranslateTransform3D(x,y,z)};
            if(!moving)station.Children.Add(StoneWheel);
            (produce??=[]).Add(station);
        }
        void FinishingBench(Tile kind,int x,int y,int z){
            void B(string colour,double a,double b,double c,double w,double h,double d,double roll=0)=>
                C(colour,x*32+16+a,y*32+b,z*32+16+c,w,h,d,0,roll);
            const string oak="#93552E",edge="#573322",cut="#DFAB63",iron="#414652",rim="#818997",
                brass="#D49743",coal="#292733",blade="#C6CED1",rock="#777469";
            bool saw=kind==Tile.Stonecutter;
            foreach(int a in new[]{-12,12})foreach(int c in new[]{-11,11}){
                B(saw?rock:oak,a,0,c,5,21,5);
                B(saw?iron:edge,a,0,c,6,3,6);
                B(iron,a,16,c,5.5,2,5.5);
                B(brass,a,16.3,c+2.9,1.4,1.4,.6);
            }
            B(edge,0,4,0,28,2,23);
            B(saw?iron:edge,0,18,0,30,4,27);
            if(!saw){
                // Laminated top, face vise, dogs and a brass-backed hand plane.
                for(int i=-2;i<=2;i++)B(i%2==0?cut:"#C58242",0,22,i*5.9,32,4,5.7);
                for(int i=-3;i<4;i++)B(edge,4*i,26,10,1.4,.25,1.4);
                foreach(int i in new[]{0,1,2})B(i==1?cut:oak,0,6+2*i,0,22-i*3,1.9,11);
                B(edge,-6,16,14,13,9,3);B(oak,-6,17,15,12,7,2);
                B(iron,-6,18,16,5,4,2);B(rim,-6,19,17,3,2,1);B(brass,-6,14,17,1,12,1,24);
                foreach(int xPin in new[]{-10,-2})B(brass,xPin,19,16,1.4,1.4,1);
                B(iron,4,26,-4,14,1.5,6);B(oak,4,27.5,-4,12,2,5);
                B(iron,5,28,-4,3,4,4,-25);B(brass,0,29,-4,2,2,3);
                B(cut,9,29,-4,2,3,3);
            }else{
                // Two iron beds expose the upper arc of the stepped cutting disk.
                B(rock,0,6,0,23,11,19);B(iron,0,9,0,24,2,20);
                B(coal,0,21,0,32,2,30);
                foreach(int s in new[]{-1,1}){
                    B(rim,0,23,8*s,32,2,13);
                    B(iron,0,25,11*s,31,1,2);
                    B(brass,12*s,20,14,2,2,1);
                }
                for(int i=-8;i<=8;i++){
                    int h=(int)Math.Sqrt(81-i*i);
                    B(rim,i,22,0,1,h,2);
                    B(blade,i,22+h,0,1,i%3==0?2:1,2);
                }
                B(iron,0,25,1.3,7,3,1);B(brass,0,25,2,3,2,1);
                B(iron,5,10,11,8,7,3);B(rim,5,11,13,6,5,1);
                B(brass,5,12,14,3,3,2);B(iron,8,12,15,7,2,1);B(oak,11,12,16,2,2,3);
                B("#B9AEA0",-9,25,6,10,3,7);B(rock,-9,28,6,9,1,6);
            }
        }
        void SolderStation(int x,int y,int z){
            double cx=32*x+16,cy=32*y,cz=32*z+16;
            void Block(string tone,double a,double b,double c,double w,double h,double d)=>
                C(tone,cx+a,cy+b,cz+c,w,h,d);
            const string steel="#45505D",bright="#9EACB6",dark="#272B33",brass="#D09A51";
            foreach(int a in new[]{-13,13})foreach(int c in new[]{-12,12}){
                Block(steel,a,0,c,3,28,3);Block(dark,a,0,c,3.6,2,3.6);
            }
            Block(dark,0,6,0,29,1,26);
            Block(steel,0,24,0,29,4,27);
            Block(bright,0,28,0,32,2,32);
            Block("#223842",0,30,0,31,.5,31);
            Block("#185264",0,30.5,0,28,.3,25);
            for(int i=-12;i<=12;i++)Block("#7CA7AF",i,30.8,11.9,.09,.04,i%4==0?1.1:.5);
            foreach(int i in new[]{-11,-6,-1,4,9})Block("#172C37",i,30.5,-13.8,4.6,.15,1.9);
            foreach(int a in new[]{-1,1})foreach(int c in new[]{-1,1})Block(brass,14.6*a,30.5,14.6*c,1,.15,1);
        }
    }
}
