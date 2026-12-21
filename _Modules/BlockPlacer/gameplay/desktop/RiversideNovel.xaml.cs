using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace BlockPlacer.Workshop;

// Imported from Neoni Town's TownNovel.xaml and TownNovel.xaml.cs at d0a742f779b.
// Riverside supplies the live resident, validated actions and world save.
internal partial class RiversideNovel:UserControl
{
    readonly Queue<(string name,string text)> log=new();
    readonly HashSet<(string name,string text)> seen=[];
    Func<string> save=null!;
    Action leave=null!;
    internal Action? Exit {get;set;}
    internal void WaitForHost()=>Waiting.Visibility=Visibility.Visible;
    void ExitChat(object sender,RoutedEventArgs e){e.Handled=true;Exit?.Invoke();}
    bool auto,reply,wasRead;
    double elapsed,noticeTime;
    int letters=38;
    double delay=2;
    string line="";
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(25)};
    long last;

    internal RiversideNovel(){
        InitializeComponent();
        timer.Tick+=(_,_)=>{
            long now=Environment.TickCount64;
            Tick(Math.Min(.2,(now-last)/1000d));
            last=now;
        };
        Loaded+=(_,_)=>{last=Environment.TickCount64;timer.Start();};
        Unloaded+=(_,_)=>timer.Stop();
    }
    internal void ResetHistory(){
        seen.Clear();log.Clear();
    }
    internal void Dismiss(){
        timer.Stop();SetPlay(false);
        Speaker.Source=Activity.Source=null;
        Replies.Children.Clear();Sheet.Children.Clear();
        leave=null!;save=null!;Exit=null;
        Waiting.Visibility=Visibility.Collapsed;
    }
    internal void Present(string name,string role,ImageSource portrait,int hearts,string relationship,
        string cue,string speech,string detail,ImageSource? activity,Func<string> record,Action? advance,bool menu){
        save=record;reply=advance!=null;leave=advance??(()=>{});
        Who.Text=name;Who.ToolTip=role;
        Speaker.Source=portrait;Activity.Source=activity;
        Relationship.Text=relationship;
        ShowBond(hearts);
        Interface.Visibility=Visibility.Visible;
        Notice.Visibility=Shade.Visibility=Waiting.Visibility=Visibility.Collapsed;
        Replies.Children.Clear();
        ReplyScroll.ScrollToTop();
        NextMark.Visibility=reply?Visibility.Visible:Visibility.Collapsed;
        Lead.Text=cue;Detail.Text=detail;
        Lead.Visibility=cue.Length==0?Visibility.Collapsed:Visibility.Visible;
        Detail.Visibility=detail.Length==0?Visibility.Collapsed:Visibility.Visible;
        line=speech;
        wasRead=seen.Contains((name,line));
        const string answer="You  /  ";
        if(cue.StartsWith(answer,StringComparison.Ordinal))Remember("You",cue[answer.Length..]);
        if(!menu)Remember(name,line);
        elapsed=0;
        Speech.Text=menu || letters==0 || Window.GetWindow(this)?.IsVisible!=true?line:"";
    }
    internal void AddReply(string label,string shortcut,Action? action,FrameworkElement? preview=null){
        if(label.Length==0)return;
        var b=Option(label,()=>{Read();action?.Invoke();});
        b.Width=326;b.ToolTip=shortcut.Length==0?null:shortcut;
        b.IsEnabled=action!=null;
        if(!b.IsEnabled)b.Opacity=.65;
        b.HorizontalContentAlignment=HorizontalAlignment.Left;
        if(preview==null)b.ContentTemplate=(DataTemplate)Resources["ReplyText"];
        else b.Content=new DockPanel{Children={preview,new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap,
            Margin=new(10,0,0,0),VerticalAlignment=VerticalAlignment.Center}}};
        Replies.Children.Add(b);
    }
    internal void ScrollToReply(int index){
        ReplyScroll.UpdateLayout();
        if(index<Replies.Children.Count && Replies.Children[index] is FrameworkElement item)
            ReplyScroll.ScrollToVerticalOffset(item.TranslatePoint(new(),Replies).Y-item.Margin.Top);
    }
    internal void Read()=>seen.Add((Who.Text,line));
    internal bool Handle(Key key){
        if(key==Key.Escape){Exit?.Invoke();return true;}
        if(Interface.Visibility!=Visibility.Visible){Interface.Visibility=Visibility.Visible;return true;}
        if(Shade.Visibility==Visibility.Visible){
            if(key==Key.PageUp){Scroll.PageUp();return true;}
            if(key==Key.PageDown){Scroll.PageDown();return true;}
            if(key is Key.Back or Key.Y)Shade.Visibility=Visibility.Collapsed;
            return true;
        }
        if(ReplyScroll.ScrollableHeight>0){
            switch(key){
                case Key.PageUp:ReplyScroll.PageUp();return true;
                case Key.PageDown:ReplyScroll.PageDown();return true;
                case Key.Home:ReplyScroll.ScrollToTop();return true;
                case Key.End:ReplyScroll.ScrollToBottom();return true;
            }
        }
        if(key==Key.F5){Toast(save());return true;}
        if(key==Key.Space){AdvanceLine();return true;}
        return false;
    }
    void Toast(string text){
        Status.Text=text;
        Notice.Visibility=Visibility.Visible;
        noticeTime=2.6;
    }
    void Remember(string name,string text){
        if(log.Count>=120)log.Dequeue();
        log.Enqueue((name,text));
    }
    // The display has its own scale, independent of dialogue thresholds.
    internal const int HeartCount=10;
    internal void ShowBond(int points,int steps=0){
        string score="Affection: "+(points+steps/16m);
        Bond.ToolTip=score;
        AutomationProperties.SetName(Bond,score);
        if(Bond.Children.Count==0)
            for(int i=0;i<HeartCount;i++)
                Bond.Children.Add(new TextBlock{FontFamily=new FontFamily("Segoe MDL2 Assets"),
                    FontSize=19,Foreground=new SolidColorBrush(Color.FromRgb(255,144,124)),Margin=new Thickness(0,0,6,0)});
        for(int i=0;i<Bond.Children.Count;i++){
            var h=(TextBlock)Bond.Children[i];
            bool part=i==points && steps>0;
            h.Text=i<points || part?"\uE00B":"\uE006";
            h.OpacityMask=part?new LinearGradientBrush(new GradientStopCollection{
                new(Colors.White,steps/16d),new(Color.FromArgb(65,255,255,255),steps/16d)},0):null;
        }
    }
    static Button Option(string label,Action action){
        var b=new Button{Content=label};
        AutomationProperties.SetName(b,label);
        b.Click+=(_,e)=>{e.Handled=true;action();};
        return b;
    }
    void SetPlay(bool on){
        auto=on;
        PlayButton.Content=on?"\uE769":"\uE768";
        PlayButton.ToolTip=on?"Pause":"Play";
    }
    internal void Tick(double dt){
        if(Interface.Visibility!=Visibility.Visible || Shade.Visibility==Visibility.Visible || Waiting.Visibility==Visibility.Visible)return;
        if(Notice.Visibility==Visibility.Visible && (noticeTime-=dt)<=0)Notice.Visibility=Visibility.Collapsed;
        elapsed+=dt;
        if(Speech.Text.Length<line.Length){
            var count=letters==0?line.Length:Math.Min(line.Length,(int)(elapsed*letters));
            if(count>Speech.Text.Length)Speech.Text=line[..count];
        }
        if(auto && reply && IsHitTestVisible && IsEnabled && elapsed>=delay+(letters==0?0:(double)line.Length/letters))AdvanceLine();
    }
    void AdvanceLine(){
        if(Speech.Text.Length<line.Length){Speech.Text=line;elapsed=0;return;}
        Read();
        if(reply)leave();
    }
    void Play(object sender,RoutedEventArgs e){
        SetPlay(!auto);
        Toast(auto?(reply?"Playing":"Waiting for your choice"):"Paused");
        if(auto && Speech.Text==line)elapsed=letters==0?0:(double)line.Length/letters;
    }
    void Skip(object sender,RoutedEventArgs e){
        if(!wasRead){Toast("New dialogue");return;}
        Speech.Text=line;
        if(reply)AdvanceLine();else Toast("Waiting for your choice");
    }
    void SaveTown(object sender,RoutedEventArgs e)=>Toast(save());
    void HideDialogue(object sender,RoutedEventArgs e)=>Interface.Visibility=Visibility.Hidden;
    void Backdrop(object sender,MouseButtonEventArgs e){
        if(Interface.Visibility!=Visibility.Visible)Interface.Visibility=Visibility.Visible;
        else if(Shade.Visibility!=Visibility.Visible && Waiting.Visibility!=Visibility.Visible)AdvanceLine();
        e.Handled=true;
    }
    void Continue(object sender,MouseButtonEventArgs e){AdvanceLine();e.Handled=true;}
    void Panel(string title){
        Notice.Visibility=Visibility.Collapsed;
        Heading.Text=title;
        Sheet.Children.Clear();
        Shade.Visibility=Visibility.Visible;
    }
    void Back(object sender,RoutedEventArgs e)=>Shade.Visibility=Visibility.Collapsed;
    void History(object sender,RoutedEventArgs e){
        Panel("Chat log");
        foreach(var (name,words) in log){
            Sheet.Children.Add(new TextBlock{Text=name,Foreground=(Brush)Resources["Ink"],FontWeight=FontWeights.Bold,
                FontSize=22,Margin=new(2,12,0,2)});
            Sheet.Children.Add(new TextBlock{Text=words,FontSize=23,TextWrapping=TextWrapping.Wrap});
        }
        Scroll.ScrollToEnd();
    }
    void Preferences(object sender,RoutedEventArgs e){
        Panel("Settings");
        void Setting(string name,string[] labels,int selected,Action<int> change){
            Sheet.Children.Add(new TextBlock{Text=name,FontSize=24,Margin=new(2,20,0,6)});
            var row=new System.Windows.Controls.Primitives.UniformGrid{Rows=1};
            for(int i=0;i<labels.Length;i++){
                int k=i;
                var b=Option(labels[i],()=>{change(k);Preferences(sender,e);});
                if(k==selected){
                    b.BorderBrush=(Brush)Resources["Ink"];
                    b.Background=(Brush)Resources["Title"];
                }
                row.Children.Add(b);
            }
            Sheet.Children.Add(row);
        }
        int[] speeds=[20,38,70,0];
        Setting("Text speed",["Slow","Normal","Fast","Instant"],Array.IndexOf(speeds,letters),i=>letters=speeds[i]);
        Setting("Play delay",["1 second","2 seconds","4 seconds"],delay==1?0:delay==2?1:2,i=>delay=1<<i);
        Scroll.ScrollToTop();
    }
}
