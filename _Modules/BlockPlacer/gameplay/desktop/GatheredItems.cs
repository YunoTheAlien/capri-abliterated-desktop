using System.Windows.Controls;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    static readonly Dictionary<Tile,Model3D> gathered=new();
    internal static Model3D GatheredModel(Tile item){
        if(gathered.TryGetValue(item,out var cached))return cached;
        Tile source=FoodBase(item);
        if(source!=item)return gathered[item]=InfusedModel(item,(Model3DGroup)GatheredModel(source));
        if(item==Tile.Apple)return Icon(item).Terrain;
        var b=new Batch();
        switch(item){
            case Tile.Snowball:
                int[] widths=[12,18,23,26,28,28,26,23,18,12];
                for(int i=0;i<widths.Length;i++){
                    int d=widths[i];
                    string tint=i switch{0 or 1=>"#8DBDDA",2 or 3=>"#BDDFF6",4 or 5=>"#DBF1FD",_=>"#FAFEFF"};
                    b.C(tint,0,i*2.7,0,d,2.7,d*.55);
                    b.C(tint,0,i*2.7,0,d*.55,2.7,d);
                    b.C(tint,0,i*2.7,0,d*.81,2.7,d*.81);
                }
                b.C("#FFFFFF",4,17,12.8,4,3,1);
                b.C("#CBEBFA",-3,27,1,3,.5,2);
                break;
            case Tile.Seeds:
                foreach(var (x,z,h) in new[]{(-9,-4,2),(1,-6,2),(9,0,2),(-5,5,2),(4,7,2),(0,1,8)}){
                    b.C("#975123",x,h,z,6,4,10);
                    b.C("#E3A542",x,h+2,z,7,3,9);
                    b.C("#FFD97A",x,h+5,z,5,2,7);
                    b.C("#AC6B2A",x,h+6,z,1.4,1.2,6);
                    b.C("#F3C565",x,h+2,z-5,3,3,4);
                }
                break;
            case Tile.WoodAsh:
                b.C("#504C51",0,0,0,24,4,16);b.C("#837F81",-2,4,0,17,4,14);
                b.C("#A6A1A0",0,8,0,12,3,9);b.C("#D4CBC0",-1,11,1,6,2,5);
                b.C("#B8AD9D",8,4,6,5,2,4);b.C("#383442",-6,8,5,3,2,3);
                break;
            case Tile.Chalk:
                for(int i=-1;i<=1;i++){
                    int h=i==0?24:17;
                    b.C("#D3CABB",i*7,0,0,6,h,6);b.C("#F9F2DD",i*7,h,0,6,2,6);
                    b.C("#FFFBE7",i*7-2,0,3,2,h,1);
                }
                break;
            case Tile.VineScraps:
                foreach(var (x,z,y,s) in new[]{(-8,-4,2,1),(5,-5,4,-1),(-1,5,7,1),(7,3,9,-1)}){
                    for(int i=-2;i<=2;i++){
                        int u=x+s*i*2,v=z+i*3;
                        b.C("#40552A",u,y,v,4,3,4);
                        b.C("#88A54C",u,y+2,v,2,1,3);
                        if(i is -1 or 1){
                            b.C("#507633",u+i*3,y+1,v,6,2,5);
                            b.C("#A5BA54",u+i*5,y+3,v,3,1,3);
                        }
                    }
                    b.C("#D2AA66",x+s*4,y+2,z+7,3,1,2);
                }
                break;
            case Tile.Litter:
                foreach(var (x,z,y,leaf) in new[]{(-7,-4,0,"#8D4823"),(6,-2,2,"#AB6C2C"),(-3,6,4,"#D08326"),(4,2,7,"#A8A03B")}){
                    for(int i=-2;i<=2;i++){
                        int w=12-Math.Abs(i)*4;
                        b.C(leaf,x+i*2,y+Math.Abs(i),z+i*3,w,2,4);
                        b.C("#784620",x+i*2,y+Math.Abs(i)+2,z+i*3,1.6,.6,3);
                    }
                    b.C("#6D4225",x+5,y+2,z+9,2,1,6);
                }
                break;
            case Tile.Berries:
                foreach(var (x,z,y) in new[]{(-7,-5,0),(6,-4,1),(-3,6,0),(6,5,5),(-2,0,9)}){
                    b.C("#7D1725",x,y,z,9,4,9);
                    b.C("#C5202A",x,y+3,z,12,6,11);
                    b.C("#ED3234",x,y+9,z,8,2,8);
                    b.C("#FF977B",x+2,y+7,z+5.5,3,2,1);
                }
                b.C("#516B18",-3,19,0,3,7,3);
                b.C("#61932B",2,22,-2,10,3,7);
                b.C("#92BB35",8,25,-3,7,2,4);
                break;
            default:Provision(b,item);break;
        }
        var layers=b.Build();
        return gathered[item]=item==Tile.StarShard?layers.Clear:layers.Terrain;
    }
    internal static Viewport3D GatheredIcon(Tile item,int size){
        var mesh=GatheredModel(item);
        var centre=item switch{Tile.Snowball=>13,Tile.Litter or Tile.VineScraps=>6,Tile.Seeds=>8,_=>13};
        var view=new Viewport3D{Width=size,Height=size,IsHitTestVisible=false};
        var dir=new Vector3D(-2,item is Tile.Seeds or Tile.Litter or Tile.VineScraps?-5:-2,-4);
        view.Camera=new OrthographicCamera(new Point3D(0,centre/32d,0)-dir,dir,new(0,1,0),1.12);
        Light(view);view.Children.Add(new ModelVisual3D{Content=mesh});
        return view;
    }
}
