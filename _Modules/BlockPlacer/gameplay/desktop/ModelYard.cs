using System.IO.Compression;
using System.Numerics;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    sealed partial class Batch
    {
        public void Stock(double[] data){
            var palette=new Dictionary<int,string>();
            Point3D Vertex(int i)=>new(32*data[i],32*data[i+1],32*data[i+2]);
            for(int i=0;i<data.Length;i+=13){
                int rgb=(int)data[i];
                if(!palette.TryGetValue(rgb,out var tone))palette[rgb]=tone=$"#{rgb:X6}";
                Facet(tone,Vertex(i+1),Vertex(i+4),Vertex(i+7),Vertex(i+10));
            }
        }
    }
    internal static Model3D StockModel(double[] data){
        var b=new Batch();b.Stock(data);
        return b.Build().Terrain;
    }
}

public sealed partial class WorkshopWindow
{
    // The catalogue only exists in the opt-in yard. Never read a player snapshot here.
    readonly bool reviewYard;
    sealed record Variant(string label,double[] data);
    sealed record Exhibit(string label,string group,double[] data,Variant[] variants);
    sealed record Stand(string Label,string Group,Vector3 Centre);
    readonly List<Stand> stands=[];
    TextBlock? yardTitle;
    int selectedStand;
    internal int StandCount=>stands.Count;
    internal string StandLabel=>stands[selectedStand].Label;
    const int deck=64;

    void CreateYard(){
        using var file=typeof(WorkshopWindow).Assembly.GetManifestResourceStream("CraftStock.bin")
            ??throw new InvalidOperationException("Open BlockPlacer Models from the crafting review build.");
        using var gzip=new GZipStream(file,CompressionMode.Decompress);
        var items=JsonSerializer.Deserialize<Exhibit[]>(gzip)!;
        const int cols=5;
        void Place(Exhibit item,double[] data,string suffix){
            int x=(stands.Count%cols-2)*4,z=-(stands.Count/cols)*5;
            int level=deck+1;
            var model=LandView.StockModel(data);
            var b=model.Bounds;
            double scale=1.32/Math.Max(b.SizeX,Math.Max(b.SizeY,b.SizeZ));
            if(scale*b.SizeY>.6)level=deck;
            else Land.Set(new(x,deck,z),Tile.Flagstone);
            var move=new Transform3DGroup();
            move.Children.Add(new ScaleTransform3D(scale,scale,scale));
            move.Children.Add(new TranslateTransform3D(x+.5-scale*(b.X+b.SizeX/2),level-scale*b.Y,z+.5-scale*(b.Z+b.SizeZ/2)));
            field!.View.Children.Add(new ModelVisual3D{Content=model,Transform=move});
            stands.Add(new(item.label+suffix,item.group,new(x+.5f,level+(float)(scale*b.SizeY/2),z+.5f)));
        }
        foreach(var item in items){
            foreach(var v in item.variants)Place(item,v.data," · "+v.label);
            Place(item,item.data,"");
        }
        int end=-((stands.Count-1)/cols)*5-4;
        for(int x=-12;x<=12;x++)for(int z=end;z<=5;z++){
            bool edge=Math.Abs(x)==12||z==end||z==5;
            Land.Set(new(x,deck-1,z),z%5==0?Tile.Flagstone:Tile.Planks);
            if(edge)for(int h=0;h<2;h++)Land.Set(new(x,deck+h,z),Tile.Glass);
        }
        Walker.Creative=true;
        yardTitle=Text("",18,Brushes.Wheat,true);
        var stack=new StackPanel();
        stack.Children.Add(yardTitle);
        stack.Children.Add(Text("Walk and look around    ·    ←  →  Model    ·    PgUp / PgDn  Group    ·    Esc  Exit",14,Brushes.White));
        root.Children.Add(new Border{Child=stack,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,
            Margin=new Thickness(10),Padding=new Thickness(16,8,16,8),Background=new SolidColorBrush(Color.FromArgb(218,26,19,13)),IsHitTestVisible=false});
        Visit(0);
    }

    internal void Visit(int i){
        selectedStand=(i+stands.Count)%stands.Count;
        var at=stands[selectedStand].Centre;
        Walker.Feet=new(at.X+1.25f,deck,at.Z+2.05f);
        Walker.Yaw=-.548f;Walker.Pitch=MathF.Atan2(at.Y-Walker.Eye().Y,2.4f);
        OutdoorAim();
    }

    void YardCaption(){
        if(yardTitle==null)return;
        float best=0;
        for(int i=0;i<stands.Count;i++){
            var d=stands[i].Centre-Walker.Eye();
            float score=Vector3.Dot(Vector3.Normalize(d),Walker.Direction())-.067f*d.Length();
            if(score>best){best=score;selectedStand=i;}
        }
        yardTitle.Text=$"{selectedStand+1} / {stands.Count}     {stands[selectedStand].Group}     ·     {StandLabel}";
    }

    bool YardKey(Key key,bool repeat){
        if(repeat)return true;
        if(key==Key.Escape){Close();return true;}
        if(key is Key.Left or Key.Right){Visit(selectedStand+(key==Key.Left?-1:1));return true;}
        if(key is Key.PageUp or Key.PageDown){
            int i=selectedStand,step=key==Key.PageUp?-1:1;
            do{i=(i+step+stands.Count)%stands.Count;}while(stands[i].Group==stands[selectedStand].Group);
            while(i>0&&stands[i-1].Group==stands[i].Group)i--;
            Visit(i);return true;
        }
        return OutdoorKey(key);
    }
}
