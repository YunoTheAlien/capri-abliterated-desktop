using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using BlockPlacer.Gameplay;
using BlockPlacer.Rendering;
using System.Windows.Media.Media3D;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    Species guideKind=Species.Fox;
    // One drag rotates both forms without constructing any new mesh or panel.
    AxisAngleRotation3D? guideSpin;
    internal void SpinGuide(double delta){
        if(panel!=PanelId.Guide || guideSpin==null)return;
        guideAngle=Math.IEEERemainder(guideAngle+delta,360);
        guideSpin.Angle=guideAngle;
    }
    bool guideMachine;
    double guideAngle,guideOffset;
    bool guideFromTame;
    void OpenGuide()=>OpenGuide(null);
    void OpenGuide(Species? fromTame){
        guideFromTame=fromTame!=null;
        if(fromTame is Species kind)guideKind=kind;
        guideAngle=0;guideOffset=-1;guideMachine=false;
        OpenPanel(PanelId.Guide);
    }
    // DESIGN LOCK — 3015, approved 17 Dec 2026. Keep this layout unchanged,
    // including shared row styles. Reopen only at the owner's request.
    // changelogs/60-BlockPlacer/3015_BlockPlacer_GuideList.png
    void ShowGuide(){
        var body=new StackPanel{Width=734};
        var bar=new DockPanel();
        var close=CloseScreen();
        DockPanel.SetDock(close,Dock.Right);bar.Children.Add(close);
        bar.Children.Add(Heading("FIELD GUIDE","Field guide",guideFromTame));body.Children.Add(bar);
        var grid=TableLine(237,0);grid.Height=406;body.Children.Add(grid);
        var rows=new StackPanel();
        var scroll=new ScrollViewer{Content=rows,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var kinds=Enum.GetValues<Species>().OrderBy(s=>Wildlife.Breeds[s].Name).ToArray();
        var icons=new Border[kinds.Length];
        const int pitch=54;
        if(guideOffset<0)guideOffset=Math.Max(0,Array.IndexOf(kinds,guideKind)-2)*pitch;
        for(int i=0;i<kinds.Length;i++){
            var kind=kinds[i];
            var box=icons[i]=new Border{Width=44,Height=42};
            var name=Wildlife.Breeds[kind].Name;
            var choice=ChoiceRow(box,name,Wildlife.HabitatHint(kind),kind==guideKind,()=>{
                guideKind=kind;guideAngle=0;guideMachine=false;guideOffset=scroll.VerticalOffset;ShowGuide();
            },true);
            choice.Height=pitch-4;choice.ToolTip=name;
            rows.Children.Add(choice);
        }
        // Keep just the visible thumbnails. Scrolling a row never rebuilds the comparison.
        void Thumbnails(double y,double h){
            for(int i=0;i<kinds.Length;i++){
                if(i*pitch>=y+h || (i+1)*pitch<=y)icons[i].Child=null;
                else icons[i].Child??=LandView.Portrait(kinds[i],44,42,55,Land.CrystalZone);
            }
        }
        Thumbnails(guideOffset,370);
        scroll.ScrollChanged+=(_,_)=>Thumbnails(scroll.VerticalOffset,scroll.ViewportHeight);
        scroll.ScrollToVerticalOffset(guideOffset);
        var library=new DockPanel();
        var heading=SectionBand("WILDLIFE",kinds.Length.ToString());
        DockPanel.SetDock(heading,Dock.Top);library.Children.Add(heading);library.Children.Add(scroll);
        At(grid,0,WornPanel(library,3));
        var info=new StackPanel();
        var breed=Wildlife.Breeds[guideKind];
        var views=new UniformGrid{Rows=1,Height=241,Background=System.Windows.Media.Brushes.Transparent,Focusable=true,
            Cursor=System.Windows.Input.Cursors.Hand,ToolTip="Drag to rotate"};
        var spin=guideSpin=new AxisAngleRotation3D(new(0,1,0),guideAngle);
        Point last=default;
        views.MouseLeftButtonDown+=(_,e)=>{
            last=e.GetPosition(views);views.Focus();views.CaptureMouse();e.Handled=true;
        };
        views.MouseMove+=(_,e)=>{
            if(!views.IsMouseCaptured)return;
            var at=e.GetPosition(views);
            SpinGuide((at.X-last.X)*.8);last=at;
        };
        views.MouseLeftButtonUp+=(_,e)=>{views.ReleaseMouseCapture();e.Handled=true;};
        views.KeyDown+=(_,e)=>{
            if(e.Key is System.Windows.Input.Key.Left or System.Windows.Input.Key.Right){
                SpinGuide(e.Key==System.Windows.Input.Key.Left?-15:15);e.Handled=true;
            }
        };
        if(guideMachine){
            var line=new StackPanel();
            line.Children.Add(Text(guideKind switch {
                Species.Raptor=>"Mechanical raptor", Species.PlateBack=>"Tidemark  ·  Mechanical Stegosaurus",
                Species.ThreeHorn=>"Coppercrest  ·  Mechanical Triceratops",
                Species.LongNeck=>"Skyreach  ·  Mechanical Apatosaurus",
                _=>"Kilnback  ·  Mechanical T. rex"},16,bright,true));
            line.Children.Add(LandView.Portrait(guideKind,454,190,53,false,true,spin:spin));
            views.Children.Add(WornPanel(line,3));
        }else foreach(bool night in new[]{false,true}){
            var form=Wildlife.FormOf(guideKind,night);
            var portrait=new StackPanel();
            portrait.Children.Add(SectionBand(night?"CRYSTAL BASIN":"RIVERSIDE"));
            portrait.Children.Add(Text(form.Name,16,night?gold:bright,true));
            portrait.Children.Add(LandView.Portrait(guideKind,207,146,71,night,spin:spin));
            var meal=AnimalFood.Meal(guideKind,night);var treat=AnimalFood.Treat(guideKind,night);
            var diet=Line();diet.Children.Add(ItemArt(meal,24));
            diet.Children.Add(Compact(Label(meal),12,bright));
            diet.Children.Add(ItemArt(treat,24));
            diet.ToolTip=Label(meal)+" · Breed with one "+Label(treat).ToLowerInvariant();
            portrait.Children.Add(diet);
            views.Children.Add(WornPanel(portrait,3));
        }
        info.Children.Add(views);
        var scale=new DockPanel();
        void Choice(string label,bool selected,Action toggle){
            var item=Small(label,()=>{toggle();guideOffset=scroll.VerticalOffset;ShowGuide();},selected);
            item.MinWidth=58;DockPanel.SetDock(item,Dock.Right);scale.Children.Add(item);
        }
        if(guideKind is Species.Raptor or Species.Tyrannosaur or Species.PlateBack or Species.ThreeHorn or Species.LongNeck)
            Choice("Tech",guideMachine,()=>guideMachine=!guideMachine);
        scale.Children.Add(Compact($"Height   {breed.Height:0.##} blocks     ·     Explorer   {Explorer.Height/Explorer.Units:0.##}",13,muted,true));
        info.Children.Add(scale);
        if(guideMachine){
            info.Children.Add(Text("Design preview only",14,gold));
            At(grid,1,WornPanel(info,4));FitPanel(body);return;
        }
        info.Children.Add(SectionBand("CAPTURE AND DROPS"));
        var details=Line();
        var crystal=Wildlife.Required(breed);
        details.Children.Add(ItemArt(crystal,35));
        details.Children.Add(Text(Label(crystal),14,bright,true));
        details.Children.Add(Text(Wildlife.HabitatHint(guideKind),14,muted));
        info.Children.Add(details);
        var drops=Line();
        // Keep 3015's compact row. Hover for the full-grown yield.
        drops.ToolTip=string.Join("\n",Wildlife.Drops(guideKind).Select(d=>$"{Label(d.Item)}  × {d.Count}"));
        drops.Children.Add(ItemArt(breed.Trophy,37));drops.Children.Add(Text(Label(breed.Trophy),14,gold,true));
        drops.Children.Add(ItemArt(breed.Coat,27));
        if(breed.Meat>0)drops.Children.Add(ItemArt(Tile.RawMeat,27));
        if(AnimalFood.HasPrimeCut(breed))drops.Children.Add(ItemArt(Tile.PrimeMeat,27));
        info.Children.Add(drops);
        At(grid,1,WornPanel(info,4));FitPanel(body);
    }
}

sealed partial class LandView
{
    internal static readonly Lazy<GeometryModel3D> GuideExplorer=new(()=>ExplorerModel.Make(
        Explorer.Build(Explorer.Outfit.Where(p=>!p.Default).Select(p=>p.Id).ToHashSet())));

    // Both meshes stand on the same baseline. Only the camera zoom changes.
    internal static Viewport3D BesideExplorer(Species kind,bool mechanical,CoatPalette palette=CoatPalette.Original,AxisAngleRotation3D? spin=null){
        var model=Rig(kind,false,true,false,mechanical,palette)[0].Mesh;
        var actor=GuideExplorer.Value;
        var rotation=new RotateTransform3D(new AxisAngleRotation3D(new(0,1,0),125));
        var human=rotation.TransformBounds(actor.Bounds);
        var a=model.Bounds;
        double span=(spin==null?a.SizeZ:Math.Sqrt(a.SizeZ*a.SizeZ+a.SizeX*a.SizeX))+human.SizeZ+.59,high=Math.Max(a.SizeY,human.SizeY);
        double width=Math.Max(span,high*454/169)*1.08;
        var v=new Viewport3D{Width=454,Height=169,IsHitTestVisible=false,
            Camera=new OrthographicCamera(new(45,high/2,0),new(-1,0,0),new(0,1,0),width)};
        Light(v);
        var pose=new Transform3DGroup();
        pose.Children.Add(rotation);
        pose.Children.Add(new TranslateTransform3D(0,-human.Y,span/2-human.Z-human.SizeZ));
        v.Children.Add(new ModelVisual3D{Content=actor,Transform=pose});
        var place=new Transform3DGroup();
        if(spin!=null)place.Children.Add(new RotateTransform3D(spin,a.X+a.SizeX/2,0,a.Z+a.SizeZ/2));
        place.Children.Add(new TranslateTransform3D(0,-a.Y,-(human.SizeZ+.59)/2-a.Z-a.SizeZ/2));
        v.Children.Add(new ModelVisual3D{Content=model,Transform=place});
        return v;
    }
}
