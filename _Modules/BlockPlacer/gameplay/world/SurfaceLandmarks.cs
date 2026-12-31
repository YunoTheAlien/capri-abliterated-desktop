using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

internal sealed partial class LandmarkPlan
{
    // Build only under a floor or pier. The outer ground and gaps in the
    // ruins keep the original profile. Suppress roots in the eaves' halo.
    void Verge(int width,int back,int front){
        for(int x=-width;x<=width;x++)for(int z=back;z<=front;z++){
            var p=site.At(x,0,z);
            clear.Add((p.X,p.Z));
        }
    }
    void Pave(int x,int z,int y,Tile face){
        var p=site.At(x,0,z);
        int ground=profile.Surface(p.X,p.Z)-site.Ground;
        for(int h=ground-1;h<y;h++)Put(x,h,z,h==y-1?DecorFooting:DecorFieldstone);
        Put(x,y,z,face);
        // Remove the natural plant or loose object at this exact cell.
        for(int h=y+1;h<=Math.Max(ground+1,y+1);h++)Put(x,h,z,Air);
    }

    void Gatehouse(){
        Verge(11,-10,11);
        int side=Roll(1,0,1)<.5?-1:1;
        // The old road is intact through the arch, broken at both shoulders.
        for(int z=-7;z<=7;z++)for(int x=-7;x<=7;x++){
            if(Math.Abs(x)<=1)Pave(x,z,1,Flagstone);
            else if(z>=2 && z<=6 || Math.Abs(x)<=5 && z>=-5 && Roll(x,1,z)<.54)
                Pave(x,z,1,Roll(x,2,z)<.28?Cobble:DecorMasonry);
        }
        for(int x=-1;x<=1;x++)Pave(x,8,1,DecorMasonrySlab);
        Pave(0,9,0,Flagstone);
        // Ease the back of the road into the natural grade at the far verge.
        var rear=site.At(0,0,-9);
        int diff=1-(profile.Surface(rear.X,rear.Z)-site.Ground);
        for(int n=0;n<2*diff;n++){
            int z=n-8;
            Pave(0,z,1-diff+(n+1)/2,n%2==0?Flagstone:DecorMasonrySlab);
        }
        foreach(int sign in new[]{-1,1}){
            int x=sign*2;
            for(int y=2;y<=6;y++)Put(x,y,4,y is 2 or 6?DecorMasonry:DecorStone);
            Put(sign,6,4,DecorStone);
            Put(sign,5,4,DecorMasonryStairs,sign>0?5:7);
            for(int z=-5;z<=1;z++){
                int height=(int)(4*Roll(sign,1,z));
                if(height==0)continue;
                Pave(5*sign,z,1,DecorFooting);
                for(int h=1;h<=height;h++)Put(5*sign,1+h,z,h==height?DecorMasonrySlab:DecorFieldstone);
            }
        }
        Put(0,6,4,DecorMasonry);
        for(int x=-2;x<=2;x++)Put(x,7,4,x==0?DecorStone:DecorMasonrySlab);

        Supplies(6*side,2,4,SupplyKind.Watch);
        // One watch tower survives. A vertical slit faces the old road.
        for(int u=3;u<=7;u++)for(int z=2;z<=6;z++){
            if(u!=3 && u!=7 && z!=2 && z!=6)continue;
            int height=6+(int)(Roll(u,5,z)*3)-(z==2?3:0);
            for(int h=1;h<=height;h++){
                if(u==3 && z==4 && h<=3 || z==6 && u==5 && h is 3 or 4)continue;
                Put(side*u,1+h,z,h==height?DecorMasonrySlab:
                    h is 1 or 5 || u is 3 or 7 && z is 2 or 6?DecorMasonry:DecorFieldstone);
            }
        }
        for(int u=3;u<=7;u++)for(int z=3;z<=5;z++){
            int height=Math.Max(0,6-u+(int)(Roll(u,8,z)*3));
            for(int h=1;h<=height;h++)Put(-side*u,1+h,z,h==height?DecorStoneSlab:h==1?Cobble:DecorMasonry);
        }
    }

    void Temple(){
        Verge(14,-14,17);
        // Three-sided ambulatory with a clear processional aisle. The
        // plinth sits above the survey's highest permitted ground.
        for(int x=-10;x<=10;x++)for(int z=-10;z<=10;z++){
            bool rim=Math.Abs(x)==10 || Math.Abs(z)==10;
            Pave(x,z,2,Math.Abs(x)<=1 || z==5?Flagstone:rim?DecorStone:DecorMasonry);
        }
        for(int x=-2;x<=2;x++)Pave(x,15,0,Flagstone);
        for(int x=-3;x<=3;x++)for(int z=11;z<=14;z++){
            int y=z<=12?2:1;
            bool edge=Math.Abs(x)==3;
            Pave(x,z,y,edge?DecorMasonry:z%2==0?DecorStoneSlab:Flagstone);
            if(edge)Put(x,y+1,z,DecorStoneSlab);
        }

        // Aligned stone bases, timber capitals and paired return beams.
        for(int x=-8;x<=8;x+=4)for(int z=-8;z<=8;z+=4){
            if(Math.Abs(x)!=8 && Math.Abs(z)!=8 || x==0 && z==8)continue;
            for(int h=3;h<=7;h++)Put(x,h,z,h switch{
                3=>DecorFooting,7=>DecorOakFrame,_=>DecorStone});
            if(z==8 && Math.Abs(x)==4){
                Put(x,6,9,DecorOakPennant);
                Put(x,7,9,DecorOakCorbel);
            }
        }
        for(int x=-9;x<=9;x++)for(int z=-9;z<=9;z++){
            int d=Math.Max(Math.Abs(x),Math.Abs(z));
            if(d>=8 || d>=5 && (x%4==0 || z%4==0))Put(x,8,z,d==9?DecorOakFrame:DecorOakBoards);
        }
        // Recessed shrine with side doors and oak screens in the window bays.
        for(int x=-5;x<=5;x++)for(int z=-6;z<=2;z++){
            if(Math.Abs(x)!=5 && z!=-6 && z!=2)continue;
            bool post=Math.Abs(x) is 2 or 5 && z is -6 or 2 || Math.Abs(x)==5 && z==-2;
            bool door=z==2 && Math.Abs(x)<=1 || Math.Abs(x)==5 && z==-1;
            for(int h=3;h<=8;h++){
                if(door && h<7)continue;
                Tile tile=h==8 || post?DecorOakFrame:h==3?DecorMasonry:
                    h is 5 or 6 && z!=-6?DecorOakLattice:DecorStone;
                Put(x,h,z,tile,Math.Abs(x)==5?1:0);
            }
        }
        for(int x=-3;x<=3;x++){
            Put(x,3,-4,DecorMasonry);
            Put(x,4,-4,Math.Abs(x)==3?DecorStone:DecorStoneSlab);
        }
        foreach(int side in new[]{-1,1}){
            Put(3*side,5,-4,DecorLantern);
            Put(side*3,8,7,DecorOakFrame);
            Put(side*3,7,7,DecorOakFrame);
            Put(side*3,6,7,DecorLantern);
        }
        for(int x=-2;x<=2;x++)for(int y=5;y<=7;y++)
            Put(x,y,-6,Math.Abs(x)+Math.Abs(y-6)==1?OrangeTerracotta:DecorMasonry);

        Supplies(Roll(0,3,-5)<.5?-4:4,3,-5,SupplyKind.Shrine);

        // Slate eaves turn the corners. A separate raised roof shelters the
        // lattice above the altar, with a terracotta frieze under each eave.
        void Slope(int x,int y,int z){
            // The high half points inward. At a hip only the inner quarter rises.
            if(Math.Abs(x)==Math.Abs(z))
                Put(x,y,z,DecorOakRoofCorner,x<0?(z<0?0:3):(z<0?1:2));
            else Put(x,y,z,DecorOakRoofStair,Math.Abs(x)>Math.Abs(z)?(x<0?1:3):(z<0?2:0));
        }
        for(int x=-10;x<=10;x++)for(int z=-10;z<=10;z++){
            int d=Math.Max(Math.Abs(x),Math.Abs(z));
            if(d>=6){
                if(d==10)Put(x,9,z,DecorOakRoofSlab);
                else if(d==9)Slope(x,9,z);
                else{
                    Put(x,9,z,DecorOakFrame);
                    if(d==8)Put(x,10,z,DecorOakRoofSlab);
                    else if(d==7)Slope(x,10,z);
                    else Put(x,10,z,OrangeTerracotta);
                }
            }
            if(d==5){
                bool pier=Math.Abs(x)%5==0 && Math.Abs(z)%5==0;
                Put(x,9,z,DecorOakFrame);
                Put(x,10,z,OrangeTerracotta);
                Put(x,11,z,pier?DecorOakFrame:DecorOakLattice,Math.Abs(x)==5?1:0);
            }
            if(d>6)continue;
            if(d==6)Put(x,12,z,DecorOakRoofSlab);
            else if(d==5)Slope(x,12,z);
            else{
                Put(x,12,z,DecorOakFrame);
                Put(x,13,z,DecorOakRoofSlab);
            }
        }
    }
}
