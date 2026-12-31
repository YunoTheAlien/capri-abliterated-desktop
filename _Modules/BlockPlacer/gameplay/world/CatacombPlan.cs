using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// Local coordinates are in blocks. Each rectangle describes walkable floor,
// including its thresholds. Cut all connected rooms before lining the shell.
internal sealed partial class LandmarkPlan
{
    readonly RiverProfile profile;
    readonly HeritageSite site;
    readonly Dictionary<(int,int,int),Dictionary<Cell,Tile>> chunks=[];
    readonly HashSet<(int,int)> clear=[];
    readonly Dictionary<Cell,BlockDesign> rotated=[];
    readonly Dictionary<Tile,BlockDesign> shapes=[];
    readonly Dictionary<(int,int),int> rooms=[];

    internal LandmarkPlan(RiverProfile profile,HeritageSite site){
        this.profile=profile;this.site=site;
        if(site.Kind==Landmark.Catacombs){
            for(int level=1;level<=5;level++)Floor(level);
            for(int level=0;level<5;level++)Flight(level);
            Entrance();
        }else if(site.Kind==Landmark.Temple)Temple();
        else Gatehouse();
        Lamps=chunks.Values.SelectMany(c=>c).Where(k=>k.Value==DecorLantern).Select(k=>k.Key).ToArray();
    }
    internal readonly Cell[] Lamps;
    internal void Apply(Valley.ChunkData data,(int,int,int) key){
        if(chunks.TryGetValue(key,out var cells))
            foreach(var (p,t) in cells)data.Put(p.X,p.Y,p.Z,t);
    }
    internal bool OpenSky(int x,int z)=>clear.Contains((x,z));
    internal BlockDesign? ShapeAt(Cell p)=>chunks.TryGetValue(p.Region,out var cells) &&
        cells.TryGetValue(p,out var tile)?rotated.GetValueOrDefault(p)??shapes.GetValueOrDefault(tile):null;

    void Put(int x,int y,int z,Tile t,int turn=0){
        var p=site.At(x,y,z);
        if(!chunks.TryGetValue(p.Region,out var cells))chunks[p.Region]=cells=[];
        cells[p]=t;
        if(!ColonyBlocks.Decor(t))return;
        if(turn!=0)rotated[p]=ColonyBlocks.Shape(t,((site.Quarter+turn)&3)|(turn&4));
        else if(!shapes.ContainsKey(t))shapes.Add(t,ColonyBlocks.Shape(t,site.Quarter));
    }
    double Roll(int x,int level,int z){
        var p=site.At(x,level,z);
        return profile.Hash(p.X,p.Y,p.Z,6611);
    }
    void Room(int x1,int z1,int x2,int z2,int height=4){
        for(int x=x1;x<=x2;x++)for(int z=z1;z<=z2;z++)
            rooms[(x,z)]=Math.Max(height,rooms.GetValueOrDefault((x,z)));
    }
    void Cut(int y){
        foreach(var ((x,z),h) in rooms){
            Put(x,y,z,Math.Abs(x)<=1 || Math.Abs(z-1)<=1?Flagstone:Roll(x,y,z)<.14?Cobble:DecorMasonry);
            for(int n=1;n<=h;n++)Put(x,y+n,z,Air);
            Put(x,y+h+1,z,Stone);
            Wall(x+1,z);Wall(x-1,z);Wall(x,z-1);Wall(x,z+1);
            void Wall(int u,int v){
                int other=rooms.GetValueOrDefault((u,v));
                if(other>=h)return;
                for(int n=other==0?0:other+1;n<=h;n++)
                    Put(u,y+n,v,n==1 || n==h?DecorMasonry:DecorFieldstone);
            }
        }
        rooms.Clear();
    }

    // Enter each level at the near end. The next stair starts beyond its
    // landmark, clear of the burial niches and on alternating sides.
    static int Stair(int level)=>level==0?0:level%2==1?26:-26;
    void Floor(int level){
        int y=-10*level,incoming=Stair(level-1),outgoing=Stair(level);
        Room(Math.Min(-16,incoming-2),-1,Math.Max(16,incoming+2),3);
        Room(-4,-5,4,4,5);
        if(level==1)Room(-2,2,2,5);
        if(level<5){
            int side=Math.Sign(outgoing);
            Room(Math.Min(11*side,outgoing)-2,-23,Math.Max(11*side,outgoing)+2,-20,5);
            if(level>1)Room(11*side-2,-21,11*side+2,-12-level*2);
        }
        if(level==1){
            Room(-21,-32,21,-5,7);
            Room(-14,-6,-10,0);
            Room(10,-6,14,0);
        }else{
            // A processional nave, two return aisles and paired vaults.
            // The far end advances as the deeper burial galleries lengthen.
            int end=-12-level*2;
            Room(-2,end-2,2,-4,6);
            Room(-15,end-1,15,end+1);
            Room(-5,end-4,5,end+2,6);
            switch(level){
                case 2: // Paired memorial chapels
                    Room(-19,end-3,-9,end+3,5);Room(9,end-3,19,end+3,5);break;
                case 3: // Cross hall for family burials
                    Room(-12,-15,12,-6,5);break;
                case 4: // A side cloister around an uncut rock core
                    int hand=Roll(0,y,0)>.5?1:-1;
                    Room(-13,end-10,13,end-3);
                    Room(-11,end-8,11,end-3,6);
                    Room(15*hand-5,end-10,15*hand+5,end-5,5);
                    Room(12*hand-1,end-9,12*hand+1,end);
                    Room(-12*hand-1,end-9,-12*hand+1,end);break;
                case 5:
                    Room(-10,end-9,10,end+1,7);
                    Room(-6,end-11,6,end-9,6);break;
            }
            foreach(int sign in new[]{-1,1}){
                int a=sign*13;
                Room(a-1,end,a+1,0);
                for(int z=-6;z>=end+4;z-=7){
                    int depth=5+(int)(Roll(a,y,z)*6);
                    int outer=a+sign*depth;
                    Room(a-3,z-1,a+3,z+1,3);
                    Room(Math.Min(a+3*sign,outer),z-2,Math.Max(a+3*sign,outer),z+2,3);
                    if(Roll(a,y,z+3)>.45)Room(-13,z,13,z,3);
                }
            }
        }
        Cut(y);
        foreach(int x in new[]{-4,4}){
            for(int h=1;h<=5;h++)Put(x,y+h,-1,h==1 || h==5?DecorMasonry:DecorStone);
            if(x!=(outgoing>0?4:-4))continue;
            Put(x,y+4,0,DecorMasonry);
            if(level==5)Put(x,y+3,0,DecorLantern);
        }
        if(level==1)Village(y);
        else Vaults(level,y);
        if(level<5)Descent(level,y,Math.Sign(outgoing));
    }

    void Descent(int level,int y,int side){
        int turn=level==1?-21:-12-level*2;
        // The same paving runs through the doorway, then turns down the stair.
        for(int a=0;a<=11;a++)Put(side*a,y,turn,Flagstone);
        for(int z=turn;z>=-21;z--)Put(side*11,y,z,Flagstone);
        for(int a=11;a<=26;a++)Put(side*a,y,-21,Flagstone);
        for(int a=0;a<3;a++)Put(side*26,y,-21+a,Flagstone);
        foreach(int z in new[]{-23,-19}){
            for(int h=1;h<=4;h++)Put(side*21,y+h,z,h is 1 or 4?DecorMasonry:DecorStone);
            Put(side*20,y+3,z,DecorOakPennant,1);
        }
        for(int z=-23;z<=-19;z++)Put(side*21,y+5,z,DecorMasonry);
        // Number the four lintels by their depth in contrasting keystones.
        for(int i=0;i<level;i++)Put(side*21,y+5,-21+i-level/2,DecorStone);
        for(int z=-22;z<=-20;z++)Put(side*21,y+4,z,z==-21?DecorStone:DecorMasonrySlab);
        Put(side*21,y+3,-21,DecorLantern);
    }

    void Vaults(int level,int y){
        int end=-12-level*2;
        foreach(int side in new[]{-1,1}){
            int aisle=side*13;
            for(int z=-6;z>=end+4;z-=7){
                int depth=5+(int)(Roll(aisle,y,z)*6);
                int head=aisle+depth*side;
                // Leave the descent and the processional path clear.
                if(level==(Roll(0,0,0)<.5?2:3) && z==-6 && side!=Math.Sign(Stair(level)))
                    Supplies(head,y+1,z,SupplyKind.Explorer);
                // Low burial chests with stone covers and recessed headstones.
                foreach(int b in new[]{z-2,z+2}){
                    for(int k=0;k<3;k++){
                        Put(head-k*side,y+1,b,DecorMasonry);
                        Put(head-k*side,y+2,b,k==0?DecorStone:DecorMasonrySlab);
                    }
                }
                if(z==-6 && side!=Math.Sign(Stair(level)))Put(aisle+2*side,y+3,z,DecorLantern);
            }
            if(level==2){
                // Recessed choir stalls face the memorial. Leave the centre aisle open.
                for(int a=12;a<=16;a+=2)foreach(int dz in new[]{-2,-1,1,2})
                    Put(side*a,y+1,end+dz,DecorOakSofa,side<0?1:3);
                foreach(int dz in new[]{-2,2}){
                    Put(19*side,y+3,end+dz,DecorOakLattice,1);
                    Put(19*side,y+4,end+dz,DecorOakLattice,1);
                }
                for(int k=-2;k<=2;k++)Put(side*18,y+1,end+k,k==0?DecorMasonry:DecorMasonrySlab);
                Put(side*18,y+2,end,DecorStone);
                Put(side*18,y+3,end,DecorLantern);
            }
            if(level==3)for(int k=5;k<=9;k+=4)for(int z=-14;z<=-10;z+=4){
                for(int h=1;h<=5;h++)Put(side*k,y+h,z,h is 1 or 5?DecorMasonry:DecorStone);
                if(k==5){
                    for(int a=6;a<=8;a++)Put(side*a,y+5,z,DecorMasonry);
                    Put(side*7,y+4,z,DecorStarPennant);
                    foreach(int inset in new[]{6,8})Put(side*inset,y+4,z,DecorStoneSlab);
                    for(int a=6;a<=8;a++){
                        Put(side*a,y+1,z,DecorFieldstone);
                        Put(side*a,y+2,z,a==7?DecorMasonry:DecorStoneSlab);
                    }
                }
                if(k!=5 || z!=(side<0?-14:-10))continue;
                Put(side*k,y+4,z+1,DecorMasonry);
                Put(side*k,y+3,z+1,DecorLantern);
            }
            if(level==4){
                // A gated stone arcade looking into the recessed rock court.
                for(int a=3;a<=11;a+=4){
                    int x=side*a;
                    for(int h=1;h<=4;h++)Put(x,y+h,end-6,DecorMasonry);
                    if(a==11)continue;
                    for(int k=1;k<=3;k++){
                        Put(x+k*side,y+4,end-6,DecorStone);
                        Put(x+k*side,y+1,end-6,DecorStoneSlab);
                    }
                }
            }
            if(level==5)for(int z=end;z>=end-8;z-=4){
                for(int h=1;h<=7;h++)Put(side*7,y+h,z,h is 1 or 6?DecorMasonry:DecorStone);
                Put(side*7,y+4,z+1,DecorOakPennant);
                Put(side*7,y+5,z+1,DecorMasonry);
                if(z!=end)continue;
                Put(side*6,y+4,z,DecorMasonry);
                Put(side*6,y+3,z,DecorLantern);
            }
            for(int z=-6;z>end+2;z-=4){
                for(int h=1;h<=6;h++)Put(2*side,y+h,z,h is 1 or 5?DecorMasonry:DecorStone);
                Put(side,y+5,z,DecorMasonry);
                Put(0,y+6,z,DecorMasonry);
            }
            for(int h=1;h<=6;h++)Put(4*side,y+h,end-2,DecorMasonry);
            if(level!=4 || side<0)continue;
            Put(3*side,y+4,end-2,DecorMasonry);
            Put(3*side,y+3,end-2,DecorLantern);
        }
        if(level==4){
            // The arcade surrounds a shallow cistern, sealed above the shrine vault.
            for(int x=-3;x<=3;x++)for(int z=end-8;z<=end-4;z++){
                if(Math.Abs(x)<3 && z<end-4 && z>end-8){
                    Put(x,y-1,z,DecorStone);
                    Put(x,y,z,Water);
                }else if(Math.Abs(x)!=3 || z!=end-6)
                    Put(x,y+1,z,DecorStoneSlab);
            }
        }
        if(level==5){
            end-=5;
            Supplies(Roll(0,y,end)<.5?-4:4,y+1,end-4,SupplyKind.Vault);
            for(int x=-5;x<=5;x++){
                int height=5-Math.Abs(x)/2;
                for(int h=1;h<=height;h++)Put(x,y+h,end-5,Math.Abs(x)%2==0?DecorStone:DecorFieldstone);
                Put(x,y+height+1,end-5,DecorMasonrySlab);
            }
        }
        int span=level==5?3:1;
        for(int x=-span;x<=span;x++){
            Put(x,y+1,end-3,DecorMasonry);
            Put(x,y+2,end-3,Math.Abs(x)==span?DecorStone:DecorMasonrySlab);
            if(level==5 && Math.Abs(x)==span)Put(x,y+3,end-3,DecorLantern);
        }
    }

    void Flight(int level){
        int centre=Stair(level),floor=-level*10;
        for(int n=0;n<=20;n++){
            int z=level==0?25-n:-19+n,y=floor-n/2;
            for(int dx=-2;dx<=2;dx++){
                int x=centre+dx;
                if(Math.Abs(dx)==2){
                    if(n>0 && n<20)for(int h=-1;h<=4;h++)
                        Put(x,y+h,z,h==1?DecorMasonry:DecorFieldstone);
                    continue;
                }
                Put(x,y-1,z,Stone);
                Put(x,y,z,n%2==1?DecorMasonrySlab:Flagstone);
                for(int h=1;h<=4;h++)Put(x,y+h,z,Air);
                // The upper side can be exposed in a natural cave. Leave it
                // as uncut rock so it cannot be mistaken for another landing.
                if(n>0 && n<20 && (level!=0 || n>=12))Put(x,y+5,z,Stone);
            }
        }
    }

    void Village(int y){
        // Leave a north-south street with a separate work apron. Doorways
        // face the street or the little court at its north end.
        int shift=(int)(Roll(1,y,2)*3);
        House(-15,-19+shift,4,4,1,false);
        House(15,-13-shift,4,3,-1,true);
        House(0,-27,5,3,0,false);
        for(int x=-20;x<=20;x++)for(int z=-31;z<=-6;z++){
            // The surrounding rock is left rough, with a vaulted roof over
            // the street. Do not bring the soffit down onto the house ridges.
            var p=site.At(x,0,z);
            double wear=profile.GroveNoise(p.X/6d,p.Z/6d,6623);
            int drop=Math.Clamp((int)Math.Round(1.1+1.35*wear+Math.Abs(x)*.05),0,3);
            if(Math.Abs(x)<=6 && z<=-23 || x<=-10 && Math.Abs(z+19-shift)<=5 ||
                x>=10 && Math.Abs(z+13+shift)<=4)drop=Math.Min(drop,1);
            for(int h=0;h<drop;h++)Put(x,y+7-h,z,h==drop-1 && wear>.42?Cobble:Stone);
            if(Math.Abs(x)<=1 || x<0 && Math.Abs(z+19-shift)<=1 && x>=-10 ||
                x>0 && Math.Abs(z+13+shift)<=1 && x<=10)
                Put(x,y,z,Flagstone);
        }
        foreach(int sign in new[]{-1,1}){
            foreach(int z in new[]{-29,-23,-6}){
                int x=sign*9;
                for(int h=1;h<=7;h++)Put(x,y+h,z,h is 1 or 5?DecorMasonry:DecorStone);
                Put(x-sign,y+5,z,DecorMasonry);
                if(z==(sign<0?-23:-6))Put(x-sign,y+4,z,DecorLantern);
                for(int k=1;k<=8;k++)Put(x-sign*k,y+6,z,Log);
                Put(0,y+6,z,Log);
            }
            for(int z=-31;z<=-7;z++){
                if(sign==1 && Math.Abs(z+21)<=2)continue;
                int depth=1+(int)(Roll(sign*21,y,z)*3);
                for(int h=1;h<=depth;h++)Put(sign*21,y+h,z,h==depth?DecorMasonrySlab:Stone);
            }
        }
        // Find a weak part of the overburden on each side of the street.
        // Independent seams at different depths leave broken roof edges.
        foreach(int side in new[]{-1,1}){
            double best=double.NegativeInfinity;
            double Fracture(int x,int z){
                var p=site.At(x,0,z);
                return profile.GroveNoise(p.X/9d,p.Z/9d,6620)+.36*profile.GroveNoise(p.X/4d,p.Z/4d,6621)
                    -.06*(profile.Surface(p.X,p.Z)-site.Ground);
            }
            for(int a=3;a<=8;a++)for(int z=-20;z<=-8;z++)best=Math.Max(best,Fracture(a*side,z));
            for(int a=2;a<=9;a++)for(int z=-21;z<=-7;z++){
                int x=a*side;
                double strength=Fracture(x,z)-best+.93;
                if(strength<-.12)continue;
                var p=site.At(x,0,z);
                if(strength>0){
                    if(strength>.13)
                        for(int dx=-2;dx<=2;dx++)for(int dz=-2;dz<=2;dz++)
                            clear.Add((p.X+dx,p.Z+dz));
                    // Partial failure retains the surface above the pocket.
                    for(int h=y+5;h<=(strength>.13?16:y+7);h++)Put(x,h,z,Air);
                    if(strength<=.13 && Roll(x,0,z)>.52)Put(x,y+7,z,Lightvine);
                }
                if(a>2 && Math.Abs(z+(side==1?13+shift:19-shift))>1){
                    if(strength>.13)Put(x,y,z,Roll(x,y,z)>.35?Grass:Gravel);
                    // Leave a clear route through the broken stone at either side.
                    if(Roll(x,y+1,z)>.65 && (strength>.13 || a%2==1 && z%2==0))
                        Put(x,y+1,z,strength>.13?Tuft:DecorStoneSlab);
                }
            }
        }
    }

    void House(int cx,int cz,int w,int d,int side,bool workshop){
        // Oak posts on masonry plinths, recessed lights, returned lintels,
        // a shallow shingle roof and a half-height continuous ridge.
        for(int dx=-w-1;dx<=w+1;dx++)for(int dz=-d-1;dz<=d+1;dz++){
            int x=cx+dx,z=cz+dz;
            int pitch=side==0?Math.Abs(dz):Math.Abs(dx);
            int eave=side==0?d:w;
            Put(x,-6,z,pitch>=eave?DecorMasonrySlab:Shingle);
            if(pitch<eave)Put(x,-5,z,pitch==0?DecorMasonry:DecorMasonrySlab);
            if(pitch==0)Put(x,-4,z,DecorMasonrySlab);
            if(Math.Abs(dx)>w || Math.Abs(dz)>d)continue;
            Put(x,-10,z,Planks);
            if(Math.Abs(dx)<w && Math.Abs(dz)<d)continue;
            bool front=side==0?dz==d:dx==side*w;
            int span=side==0?dx:dz;
            bool post=Math.Abs(dx)==w && Math.Abs(dz)==d || front && Math.Abs(span)==2;
            bool open=front && Math.Abs(span)<=1;
            Put(x,-7,z,Log);
            if(open)continue;
            Put(x,-9,z,post?DecorMasonry:DecorFieldstone);
            Put(x,-8,z,post?Log:Math.Abs(span)==3 || front?DecorOakLattice:Planks,
                Math.Abs(dx)==w?1:0);
        }
        Put(cx,-7,cz,DecorLantern);
        int frontX=cx+side*(w+1),frontZ=cz+(side==0?d+1:0);
        for(int end=-1;end<=1;end+=2){
            int postX=frontX+(side==0?end*2:0),postZ=frontZ+(side==0?0:end*2);
            Put(postX,-9,postZ,DecorStone);
            Put(postX,-8,postZ,workshop && end==1?DecorLantern:DecorStoneSlab);
        }
        Put(cx-2,-9,cz-2,workshop?DecorOakCrate:DecorOakBed);
        Put(cx+2,-9,cz-2,workshop?DecorOakTable:DecorOakCabinet);
        Put(cx+2,-9,cz+1,workshop?DecorOakCrate:DecorOakSeat);
    }

    void Entrance(){
        for(int x=-3;x<=3;x++)for(int z=31;z<=34;z++){
            var q=site.At(x,0,z);
            clear.Add((q.X,q.Z));
            int grade=profile.Surface(q.X,q.Z)-site.Ground;
            for(int h=grade+1;h<=grade+4;h++)Put(x,h,z,Air);
        }
        for(int x=-4;x<=4;x++)for(int z=14;z<=30;z++){
            var p=site.At(x,0,z);
            clear.Add((p.X,p.Z));
            if(z<25 && Math.Abs(x)>2)continue;
            if(z<25 && Math.Abs(x)==2){
                for(int y=1;y<=6;y++)Put(x,y,z,Air);
                continue;
            }
            int start=z>=25?1:5-(25-z)/2;
            for(int y=start;y<=12;y++)Put(x,y,z,Air);
            if(z>=25){
                Put(x,-1,z,Cobble);
                Put(x,0,z,Math.Abs(x)<=1?Flagstone:DecorMasonry);
            }
        }
        foreach(int side in new[]{-1,1}){
            for(int z=14;z<=26;z++){
                int h=z>=24?1:0;
                for(int k=-6;k<=h;k++)Put(side*2,k,z,k==h?DecorMasonrySlab:DecorMasonry);
            }
            for(int h=1;h<=4;h++)Put(side*2,h,26,h==1?DecorMasonry:DecorStone);
            Put(side*3,1,26,DecorMasonry);
            if(side==1)Put(side*3,2,26,DecorLantern);
        }
        for(int x=-3;x<=3;x++){
            Put(x,5,26,DecorMasonry);
            Put(x,6,26,DecorMasonrySlab);
        }
    }
}
