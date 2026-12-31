using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    readonly Border hurtEdge=new(){IsHitTestVisible=false,Visibility=Visibility.Collapsed,
        Background=new RadialGradientBrush(new GradientStopCollection{
            new(Color.FromArgb(0,189,28,16),.62),new(Color.FromArgb(155,189,28,16),1)}){RadiusX=.64,RadiusY=.64}};
    int flash;
    // Rendering can sleep between inputs while the world clock stays live.
    // Spend each millisecond only once, whichever callback reaches it first.
    internal long ConditionTime {get;private set;}
    internal bool ConditionTick(long now){
        if(now<=ConditionTime || !State.Focused || State.Page!=BlockPlacer.Gameplay.Page.Play)return false;
        int elapsed=(int)Math.Min(1000,now-ConditionTime);
        ConditionTime=now;
        return AdvanceCondition(elapsed);
    }
    bool AdvanceCondition(int ms){
        if(Walker.Creative || practice || reviewYard){
            hurtEdge.Visibility=Visibility.Collapsed;flash=0;return false;
        }
        if(lastVitals==null)ShowVitals(true);
        var result=Walker.AdvanceSurvival(Land,ms,lastVitals!.Value.max,mining!=null);
        if(result.Cause!=Injury.None){
            flash=500;hurtEdge.Visibility=Visibility.Visible;
            Notice(result.Rescued?"Back at spawn   ·   Inventory kept":result.Cause switch{
                Injury.Lava=>"Lava   ·   Get clear",Injury.Drowning=>"Out of air   ·   Swim up",
                Injury.Hunger=>"Hungry   ·   Eat something",_=>"Hard landing"
            });
        }else flash=Math.Max(0,flash-ms);
        if(flash>0)hurtEdge.Opacity=flash/500d;
        else hurtEdge.Visibility=Visibility.Collapsed;
        if(result.Cause!=Injury.None || result.Healed || lastVitals.Value.breath!=AirShown ||
            lastVitals.Value.food!=FoodShown){Changed();ShowVitals();}
        if(!result.Rescued)return false;
        CancelOutdoorTasks();
        down.Clear();sneak=default;EndMining();StopStream();throwing=null;wildEffects.Children.Clear();toolHand.Reset();
        heldArt.Visibility=Visibility.Visible;mapKey=null;DrawBelt();OutdoorAim();
        return true;
    }
}
