using System.Windows;
using System.Windows.Controls;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    void WardPanel(){
        var w=editingWard!;
        var body=SiteFrame(w.Flatten?"AREA FLATTEN":"VILLAGE WARD",620);
        var columns=TableLine(304,0);body.Children.Add(columns);
        var zone=new StackPanel();var list=new StackPanel();
        At(columns,0,WornPanel(zone));At(columns,1,WornPanel(list));
        bool square=w.Square;
        zone.Children.Add(SectionBand("ZONE"));
        var shape=VillageButton(square?"Square":"Circle",()=>{});
        shape.Click+=(_,_)=>{square=!square;shape.Content=square?"Square":"Circle";};
        zone.Children.Add(shape);
        TextBox Input(string value)=>new(){Text=value,FontSize=15,Width=90,MaxLength=6,Padding=new Thickness(4),Margin=new Thickness(3),
            Background=earth,Foreground=bright,CaretBrush=gold,BorderBrush=muted,HorizontalContentAlignment=HorizontalAlignment.Center};
        TextBox Field(string name,int value){
            var row=TableLine(156,0);var field=Input(value.ToString());
            At(row,0,Text(name,14));At(row,1,field);zone.Children.Add(row);return field;
        }
        var radius=Field("Radius",w.Radius);var up=Field("Above",w.Up);var down=Field("Below",w.Down);
        zone.Children.Add(SectionBand("OFFSET FROM WARD"));
        var x=Field("East / west",w.Offset.X);var y=Field("Up / down",w.Offset.Y);var z=Field("South / north",w.Offset.Z);
        var message=Text("",13,gold,true);body.Children.Add(message);
        var allowed=new HashSet<int>(w.Allowed);
        var entries=new StackPanel();
        // An area flatten blocks nobody; its column shows what it has collected.
        if(w.Flatten){
            list.Children.Add(SectionBand("STORE"));
            var stock=Land.Contents(w.At)?.Where(e=>e.Value>0).OrderBy(e=>e.Key.ToString()).ToArray()??[];
            foreach(var (kind,n) in stock){
                var line=Line();line.Children.Add(ItemArt(kind,24));line.Children.Add(Text(Label(kind)+"  "+n,14,bright));
                entries.Children.Add(line);
            }
            if(stock.Length==0)entries.Children.Add(Text("Empty",14,muted));
        }else{
            list.Children.Add(SectionBand("ALLOWED"));
            var row=Line();var id=Input("");
            row.Children.Add(id);
            row.Children.Add(VillageButton("Add ID",()=>{
                if(int.TryParse(id.Text,out int n) && n>0 && allowed.Count<128){allowed.Add(n);id.Clear();Names();}
            }));
            list.Children.Add(row);
        }
        list.Children.Add(new ScrollViewer{Content=entries,Height=w.Flatten?287:243,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        void Names(){
            if(w.Flatten)return;
            entries.Children.Clear();
            var nearby=Land.Lots.Where(l=>Math.Abs(l.Front.X-w.At.X)<=64 && Math.Abs(l.Front.Z-w.At.Z)<=64).SelectMany(l=>l.Staff).ToArray();
            foreach(int n in allowed.Concat(nearby.Select(t=>t.Look+1)).Distinct().ToArray()){
                bool open=allowed.Contains(n);var name=nearby.FirstOrDefault(t=>t.Look+1==n)?.Name??"";
                entries.Children.Add(VillageButton((open?"−  ":"+  ")+n+"   "+name,()=>{
                    if(open)allowed.Remove(n);else if(allowed.Count<128)allowed.Add(n);Names();
                },open));
            }
        }
        Names();
        list.Children.Add(VillageButton("Apply",()=>{
            var fields=new[]{radius,up,down,x,y,z};
            var values=fields.Select(t=>int.TryParse(t.Text,out int n)?n:9999).ToArray();
            var edit=w with{Radius=values[0],Up=values[1],Down=values[2],Offset=new(values[3],values[4],values[5]),Allowed=allowed,Square=square};
            if(!edit.Valid()){message.Text="Radius 1–256   ·   Above / below 0–256   ·   Offset ±256";return;}
            w.Radius=edit.Radius;w.Up=edit.Up;w.Down=edit.Down;w.Offset=edit.Offset;w.Allowed=allowed;w.Square=square;
            TerrainView.HideWards();Changed();Navigate(ActionId.Resume);
        },true));
        FitPanel(body,true);
    }
}
