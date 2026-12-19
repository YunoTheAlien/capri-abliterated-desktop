using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    const string WingFile="wing-contact.json";
    internal bool WingCollision {get;private set;}
    void SetWingCollision(bool value){
        if(WingCollision!=value && SaveLocal(WingFile,value))WingCollision=value;
    }
    void DrawVideo(DockPanel page){
        var body=new StackPanel();
        page.Children.Add(body);
        var group=new StackPanel();
        group.Children.Add(SectionBand("DRAW DISTANCE","BLOCKS"));
        void Radius(string label,int value,int max,Action<int> change){
            var row=TableLine(105,0,54);row.Height=36;
            At(row,0,Text(label,14,bright,true));
            var readout=Text($"{value*16}",14,gold,true);
            readout.HorizontalAlignment=HorizontalAlignment.Right;
            var slider=new Slider{Minimum=1,Maximum=max,Value=value,TickFrequency=1,IsSnapToTickEnabled=true,
                TickPlacement=System.Windows.Controls.Primitives.TickPlacement.BottomRight,IsMoveToPointEnabled=true,
                Margin=new Thickness(6),VerticalAlignment=VerticalAlignment.Center};
            AutomationProperties.SetName(slider,label+" draw distance");
            slider.ValueChanged+=(_,_)=>{
                int n=(int)Math.Round(slider.Value);change(n);readout.Text=$"{n*16}";Changed();
            };
            At(row,1,slider);At(row,2,readout);group.Children.Add(row);
        }
        Radius("Horizontal",Walker.HorizontalRegions,ExplorerState.MaxHorizontal,n=>Walker.HorizontalRegions=n);
        Radius("Vertical",Walker.VerticalRegions,ExplorerState.MaxVertical,n=>Walker.VerticalRegions=n);
        body.Children.Add(WornPanel(group,4));

        var camera=new StackPanel();
        camera.Children.Add(SectionBand("CAMERA"));
        foreach(bool third in new[]{false,true})
            camera.Children.Add(ChoiceRow(third?Showcase(Appearance(),44,48,22):ItemArt(Tile.Pick,44),
                third?"Third person":"First person","",
                Walker.ThirdPerson==third,()=>{
                    Walker.ThirdPerson=third;Changed();DrawSettings();
                }));
        body.Children.Add(WornPanel(camera,4));
        var effects=new StackPanel();
        effects.Children.Add(SectionBand("EFFECTS"));
        var row=TableLine(0,74,16,0,74);row.Height=36;
        At(row,0,Text("Particles",14,bright,true));
        var toggle=OptionButton(Walker.Particles?"On":"Off",()=>{Walker.Particles=!Walker.Particles;Changed();DrawSettings();},Walker.Particles);
        AutomationProperties.SetName(toggle,"Particles, "+(Walker.Particles?"on":"off"));
        At(row,1,toggle);
        At(row,3,Text("Wing collision",14,bright,true));
        var contact=OptionButton(WingCollision?"On":"Off",()=>{SetWingCollision(!WingCollision);DrawSettings();},WingCollision);
        contact.ToolTip="Fold wings near obstacles in flight";
        AutomationProperties.SetName(contact,"Wing collision, "+(WingCollision?"on":"off"));
        At(row,4,contact);
        effects.Children.Add(row);body.Children.Add(WornPanel(effects,4));
    }
}
