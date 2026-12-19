using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlockPlacer.Workshop;

internal sealed partial class HousePlan
{
    BitmapSource? plot;
    void OpenPlot(){
        plot??=DrawLot(KyotoKitchen.Home());
        var sheet=new Window{Owner=this,Title="Neoni House   /   Home plot",Width=1230,Height=860,
            Background=Background,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Content=new System.Windows.Controls.Image{Source=plot,Stretch=Stretch.Uniform}};
        sheet.ShowDialog();
    }
    internal static BitmapSource DrawLot(KyotoKitchen house){
        const int w=1610,h=1070,step=32,ox=KyotoKitchen.LotX,oz=KyotoKitchen.LotZ;
        var view=new DrawingVisual();
        using(var dc=view.RenderOpen()){
            SolidColorBrush Ink(string hex)=>new((Color)ColorConverter.ConvertFromString(hex));
            void Label(double x,double z,string text,double pt=17,string color="#e9dec6"){
                var f=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                    new Typeface("Segoe UI Semibold"),pt,Ink(color),1);
                dc.DrawText(f,new(x,z));
            }
            void Area(int x,int z,int dx,int dz,string color){
                dc.DrawRectangle(Ink(color),null,new(58+(x-1)*step,87+(z-1)*step,dx*step,dz*step));
            }
            dc.DrawRectangle(Ink("#171f23"),null,new(0,0,w,h));
            Label(56,22,"NEONI    /    HOUSE     •     HOME PLOT",28);
            Label(930,34,"39 × 29 tiles     /     1 m grid     /     North ↑");
            Area(1,1,39,29,"#233137");
            Area(10,19,6,2,"#507957");Area(24,19,10,6,"#735240");
            Area(18,15,3,4,"#ab834b");Area(19,19,2,4,"#ab834b");
            var site=new HashSet<(int,int)>();
            foreach(var p in house.Parts){
                int a=(int)Math.Floor(p.X/1000d),b=(int)Math.Floor(p.Z/1000d);
                for(int i=a;i<Math.Ceiling((p.X+p.W)/1000d);i++)
                    for(int j=b;j<Math.Ceiling((p.Z+p.D)/1000d);j++)site.Add((ox+i,oz+j));
            }
            foreach(var (x,z) in site){
                if(x<1 || x>39 || z<1 || z>29 || z>=19 && z<=24 && x>=24 && x<=33 ||
                    z>=19 && z<=20 && x>=10 && x<=15 || x==20 && z>=21 && z<=22)
                    throw new InvalidOperationException($"Home plot collision at {x},{z}");
                Area(x,z,1,1,"#536269");
            }
            foreach(var p in house.Parts.Where(p=>p.Group.StartsWith("floor:") && p.Y==-75)){
                int x=p.X/1000,z=p.Z/1000;
                Area(ox+x,oz+z,1,1,KyotoKitchen.HomeAisle(0,x,z)?"#b4884e":"#456a6c");
            }
            Area(ox+12,oz+8,6,7,"#456a6c");
            dc.DrawRectangle(Ink("#b4884e"),null,new(58+(ox+12.5)*step,87+(oz+7)*step,3*step,7*step));
            foreach(double side in new[]{0,4.5})
                dc.DrawRectangle(Ink("#745b46"),null,new(58+(ox+11+side)*step,87+(oz+7)*step,1.5*step,4*step));
            var line=new Pen(Ink("#49213137"),1);
            for(int j=0;j<=29;j++){
                int y=87+j*step;
                dc.DrawLine(line,new(58,y),new(1306,y));
                if(j<29)Label(20,y+6,(j+1).ToString(),13);
            }
            for(int i=0;i<=39;i++){
                int x=58+i*step;
                dc.DrawLine(line,new(x,87),new(x,1015));
                if(i<39)Label(x+6,65,(i+1).ToString(),13);
            }
            void Note(int x,int z,string label)=>Label(63+(x-1)*step,93+(z-1)*step,label,15);
            Note(14,4,"Kitchen");Note(14,6,"Dining");Note(14,10,"Lounge");
            Note(21,3,"Bath");Note(24,4,"Wash");Note(21,6,"Hall");Note(21,10,"Main bedroom");
            Note(27,5,"Studio");Note(26,12,"Down");Note(31,12,"Up");
            Note(18,14,"Porch");Note(10,19,"Crop beds");Note(25,21,"Animal pen reserve");
            Note(20,22,"Exit");Note(18,24,"2220  →  Lantern Lane");
            Label(1332,123,"ROOM DIMENSIONS",19,"#edbd7c");
            string[] rooms=["Main bedroom   5 × 5 m","Upper bedroom   5 × 4 m","Kitchen + dining   7 × 4 m","Stair hall   6 × 7 m",
                "Character   1.81 m tall","Mattress   1.64 × 2 m","Hall spacing   0.92 m","between centres"];
            for(int j=0;j<rooms.Length;j++)Label(1332,169+32*j+(j>=4?32:0),rooms[j],16);
            Label(1332,530,"GROUND PLAN",19,"#edbd7c");
            string[] keys=["Room","Circulation","Eaves and trim","Protected beds","Protected pen"];
            string[] colors=["#456a6c","#b4884e","#536269","#507957","#735240"];
            for(int i=0;i<keys.Length;i++){
                dc.DrawRectangle(Ink(colors[i]),null,new(1332,582+42*i,24,24));
                Label(1370,582+42*i,keys[i],16);
            }
            Label(1332,856,"AREA 0    /    PROPOSAL",18,"#edbd7c");
            Label(1332,900,"Existing saves unchanged",15);
            Label(57,1027,"Room dimensions follow wall centrelines.   •   Shaded cells include overhangs.   •   The upper floors share the same grid.",15);
        }
        var image=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        image.Render(view);image.Freeze();return image;
    }
}
