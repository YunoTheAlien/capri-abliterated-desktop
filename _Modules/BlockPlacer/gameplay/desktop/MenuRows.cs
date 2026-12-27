using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    static readonly Brush sectionLeather=Earth("row",298,235);

    static Border WornPanel(UIElement child,int padding=5){
        var frame=(Patina)Plate(child,padding);
        frame.BorderBrush=Brushes.Transparent;
        frame.Distressed=true;
        return frame;
    }
    static Border SectionBand(string label,string? column=null,FrameworkElement? icon=null){
        var row=new DockPanel();
        if(column!=null){
            var end=Text(column,12,muted,true);
            DockPanel.SetDock(end,Dock.Right);row.Children.Add(end);
        }
        if(icon!=null)row.Children.Add(icon);
        row.Children.Add(Text(label,13,bright,true));
        return new Border{Child=row,Background=sectionLeather,Padding=new Thickness(4,1,5,1),
            BorderBrush=wornEdge,BorderThickness=new Thickness(0,0,0,1),Margin=new Thickness(2,2,2,1)};
    }
    static Button OptionButton(object content,Action action,bool current=false){
        var button=Pick(content,action,current);
        button.Margin=new Thickness(2);button.Padding=new Thickness(6,3,6,3);
        button.MinHeight=30;
        return button;
    }

    // Settings, the roster and the guide share the same selected state.
    static Button ChoiceRow(FrameworkElement icon,string name,string detail,bool selected,Action choose,bool compact=false,bool showTick=true,bool toggle=false){
        var row=TableLine(compact?46:54,0,compact?22:28);row.Height=compact?44:50;
        icon.HorizontalAlignment=HorizontalAlignment.Center;icon.VerticalAlignment=VerticalAlignment.Center;
        At(row,0,icon);
        var description=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        void LabelLine(string text,int size,Brush colour,bool bold=false){
            var label=Compact(text,size,colour,bold);
            label.TextTrimming=TextTrimming.CharacterEllipsis;
            description.Children.Add(label);
        }
        LabelLine(name,compact?14:15,bright,true);
        if(detail.Length>0)LabelLine(detail,compact?12:13,muted);
        At(row,1,description);
        if(selected && showTick)At(row,2,Compact("✓",16,gold,true));
        var button=OptionButton(row,()=>{if(!selected || toggle)choose();},selected);
        if(compact)button.Padding=new Thickness(2);
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        System.Windows.Automation.AutomationProperties.SetName(button,name+(selected?", selected":", available"));
        return button;
    }
}
