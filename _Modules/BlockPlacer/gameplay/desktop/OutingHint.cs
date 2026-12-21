using System.Windows;
using System.Windows.Controls;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    readonly TextBlock outingLabel=new(){
        Foreground=bright,Background=Ink("DD1E1409"),FontSize=14,Padding=new Thickness(11,6,11,6),
        Margin=new Thickness(8,10,8,0),HorizontalAlignment=HorizontalAlignment.Left,
        VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false,Visibility=Visibility.Collapsed
    };
    long outingDay;
    bool showingPair;
    internal void OutingHint(){
        outingDay=Land.MarketDay;
        var trip=Land.OutingFor(Walker,Seat);
        showingPair=trip?.Company!=null;
        this.field?.ShowTrout(trip);
        if(trip==null){
            outingLabel.Visibility=Visibility.Collapsed;return;
        }
        outingLabel.Text=OutingText(trip,keys["talk"]);
        outingLabel.Visibility=Visibility.Visible;
    }
    static string OutingText(OutingCue trip,System.Windows.Input.Key talk){
        if(trip.Company is {} pair){
            int seen=(trip.Together>=1000?1:0)+(trip.Together>=3500?1:0)+(trip.Together>=6000?1:0);
            var first=Valley.TownNames[trip.Look%16];
            var (teller,listener)=pair.First?(first,pair.Name):(pair.Name,first);
            var story=TableStory(pair,trip.Look);
            string action=pair.Watching?$"Count trout   {seen} / 3":trip.Together switch{
                <2500=>$"{teller}   “{story.Start}”",<5000=>$"{listener}   “{story.Guess}”",_=>$"{teller}   “{story.End}”"
            };
            return $"{first} & {pair.Name}   ·   Stay nearby   {trip.Together/1000} / 8 s\n{action}";
        }
        var label=Valley.TownNames[trip.Look%16]+"   ·   "+Valley.OutingName(trip.Kind);
        string cue="Talk to me today";
        if(trip.Stop is {} stop){
            var (x,y,z)=stop;
            cue=trip.Together==ResidentWalk.SharedTime?$"{talk}   Spend time together":
                trip.Travelling?$"Meet at {x}, {y}, {z}":
                trip.Together==0?$"Join me at {x}, {y}, {z}":$"Stay nearby   {trip.Together/1000} / {ResidentWalk.SharedTime/1000} s";
        }
        return label+"\n"+cue;
    }
}
