using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal sealed partial class Studio
    {
        // Keep the red playhead on its own visual. Running an ordinary clip
        // doesn't have to draw the grid, captions or keys again each frame.
        internal sealed class Timeline:Grid
        {
            const int NameWidth=136,Header=24;
            int HeightPerRow=>Math.Clamp((int)((tracks.ActualHeight-Header)/Math.Max(1,editor.visibleTracks.Count)),18,22);
            static readonly Brush cursor=Ink("FF7554");
            static readonly Pen needle=new(cursor,1.6);
            static readonly Geometry cap=Geometry.Parse("M-6,0 L6,0 6,5 0,12 -6,5Z");
            static readonly Brush[] colours=[Ink("F8CC6B"),Ink("7DDBBF"),Ink("83B9F0"),Ink("FF9D74"),Ink("CC9CEA"),Ink("A7D56B")];
            static readonly Brush stripe=Ink("332519"),highlight=Ink("604115"),plain=Ink("211810"),tick=Ink("65503B");
            static readonly Pen major=new(tick,1),minor=new(Ink("463522"),1);
            static readonly Typeface face=new("Segoe UI");
            static readonly Geometry keyShape=Geometry.Parse("M0,-5.4 L5.4,0 0,5.4 -5.4,0Z");
            readonly Studio editor;
            readonly Tracks tracks;
            readonly ScrollBar rows=new(){Orientation=Orientation.Vertical,Width=14,Minimum=0,SmallChange=1};
            readonly ScrollBar frames=new(){Orientation=Orientation.Horizontal,Height=14,Minimum=1,SmallChange=1,Visibility=Visibility.Collapsed};
            readonly TranslateTransform position=new(0,14);
            int zoom=1,start=1;
            int Count=>editor.Clip.Frames;
            int Span=>Math.Max(2,(int)Math.Ceiling((double)Count/zoom));
            int VisibleRows=>Math.Max(1,(int)((tracks.ActualHeight-Header)/HeightPerRow));
            int First=>(int)Math.Round(rows.Value);
            double Unit=>Math.Max(1,tracks.ActualWidth-NameWidth-28)/(Span-1);
            double X(double frame)=>NameWidth+12+(frame-start)*Unit;
            int FrameAt(double x)=>Math.Clamp(start+(int)Math.Round((x-NameWidth-12)/Unit),start,start+Span-1);
            int? drag;
            AnimationClip? last;
            internal Timeline(Studio owner){
                editor=owner;ClipToBounds=true;
                tracks=new Tracks(this);
                ColumnDefinitions.Add(new());ColumnDefinitions.Add(new(){Width=GridLength.Auto});
                RowDefinitions.Add(new());RowDefinitions.Add(new(){Height=GridLength.Auto});
                Children.Add(tracks);
                Children.Add(new Playhead{RenderTransform=position,IsHitTestVisible=false});
                SetColumn(rows,1);Children.Add(rows);
                SetRow(frames,1);Children.Add(frames);
                tracks.SizeChanged+=(_,_)=>LayoutTracks();
                rows.ValueChanged+=(_,_)=>tracks.InvalidateVisual();
                frames.ValueChanged+=(_,_)=>{start=(int)Math.Round(frames.Value);tracks.InvalidateVisual();ShowTime(false);};
                tracks.MouseLeftButtonDown+=(_,e)=>e.Handled=Begin(e.GetPosition(tracks),Keyboard.Modifiers,e.ClickCount);
                tracks.MouseMove+=(_,e)=>Scrub(e.GetPosition(tracks));
                tracks.MouseLeftButtonUp+=(_,e)=>End(e.GetPosition(tracks));
                tracks.LostMouseCapture+=(_,_)=>drag=null;
                tracks.MouseWheel+=(_,e)=>{
                    if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control))Zoom(Math.Sign(e.Delta));
                    else rows.Value-=Math.Sign(e.Delta)*2;
                    e.Handled=true;
                };
            }

            internal bool Begin(Point p,ModifierKeys modifiers,int clicks){
                int index=First+(int)((p.Y-Header)/HeightPerRow);
                drag=null;
                if(p.Y>=Header && index<editor.visibleTracks.Count){
                    var id=editor.visibleTracks[index];
                    int f=FrameAt(p.X);
                    bool onKey=editor.Clip.Has(id,f) && Math.Abs(p.X-X(f))<=7;
                    if(!onKey || !editor.Selected.Contains(id) || modifiers!=ModifierKeys.None)
                        editor.Select(id,modifiers);
                    if(p.X<NameWidth || modifiers!=ModifierKeys.None)return true;
                    if(onKey && editor.Selected.Contains(id))drag=f;
                }
                if(p.X<NameWidth || !tracks.CaptureMouse())return false;
                editor.Seek(FrameAt(p.X));
                if(clicks==2 && p.Y>=Header && index<editor.visibleTracks.Count)editor.KeyPose();
                return true;
            }
            internal void Scrub(Point p){
                if(!tracks.IsMouseCaptured)return;
                int f=FrameAt(p.X);
                if(f!=editor.Frame)editor.Seek(f);
            }
            internal void End(Point p){
                if(!tracks.IsMouseCaptured)return;
                var from=drag;
                tracks.ReleaseMouseCapture();
                if(from.HasValue)editor.MoveKeys(from.Value,FrameAt(p.X));
            }

            void LayoutTracks(){
                rows.Maximum=Math.Max(0,editor.visibleTracks.Count-VisibleRows);
                rows.ViewportSize=rows.LargeChange=VisibleRows;
                rows.Visibility=rows.Maximum==0?Visibility.Collapsed:Visibility.Visible;
                frames.Maximum=Count-Span+1;frames.ViewportSize=frames.LargeChange=Span;
                frames.Visibility=Span<Count?Visibility.Visible:Visibility.Collapsed;
                start=Math.Clamp(start,1,Count-Span+1);
                frames.Value=start;
                tracks.InvalidateVisual();ShowTime();
            }
            internal void Zoom(int step){
                zoom=step>0?Math.Min(zoom*2,Math.Max(1,Count/4)):Math.Max(1,zoom/2);
                start=editor.Frame-Span/2;LayoutTracks();
            }
            internal void Reveal(string id){
                int row=editor.visibleTracks.IndexOf(id);
                if(row<First)rows.Value=row;
                if(row>=First+VisibleRows)rows.Value=row-VisibleRows+1;
            }
            internal void Refresh(){
                if(last?.Frames!=Count){zoom=1;start=1;}
                last=editor.Clip;LayoutTracks();
            }
            internal void ShowTime(bool follow=true){
                int f=editor.Frame;
                if(follow && (f<start || f>=start+Span))frames.Value=Math.Clamp(f-Span/2,1,Count-Span+1);
                position.X=f<start || f>=start+Span?-30:X(f);
            }
            sealed class Playhead:FrameworkElement
            {
                protected override void OnRender(DrawingContext dc){
                    dc.DrawLine(needle,new(0,0),new(0,ActualHeight));dc.DrawGeometry(cursor,null,cap);
                }
            }

            sealed class Tracks(Timeline t):FrameworkElement
            {
                protected override void OnRender(DrawingContext dc){
                    int HeightPerRow=t.HeightPerRow;
                    var owner=t.editor;
                    double w=ActualWidth,h=ActualHeight;
                    dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
                    dc.DrawRectangle(plain,null,new Rect(0,0,w,h));
                    double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
                    void Caption(string label,double x,double y,Brush ink,bool trim=false){
                        var text=new FormattedText(label,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,face,12,ink,dpi);
                        if(trim){text.MaxTextWidth=NameWidth-18;text.MaxLineCount=1;text.Trimming=TextTrimming.CharacterEllipsis;}
                        dc.DrawText(text,new(x,y));
                    }
                    int end=Math.Min(owner.visibleTracks.Count,t.First+t.VisibleRows+1);
                    dc.DrawRectangle(stripe,null,new Rect(0,0,w,Header));
                    for(int i=t.First;i<end;i++){
                        double y=Header+(i-t.First)*HeightPerRow;
                        string id=owner.visibleTracks[i];bool selected=owner.Selected.Contains(id);
                        if(selected || i%2==0)dc.DrawRectangle(selected?highlight:stripe,null,new Rect(0,y,w,HeightPerRow));
                        dc.DrawRectangle(colours[i%colours.Length],null,new Rect(4,y+6,3,10));
                        Caption(owner.JointTitle(id),14,y+2,selected?gold:bright,true);
                    }
                    Caption("JOINT TRACKS",10,3,muted);
                    dc.DrawLine(major,new(NameWidth,0),new(NameWidth,h));
                    int step=new[]{1,2,5,10,20,50,100,200,500,600}.FirstOrDefault(n=>n*t.Unit>34,600);
                    for(int f=t.start;f<t.start+t.Span;f++){
                        var x=t.X(f);
                        bool strong=f==t.start || f%step==0 && (f-t.start)*t.Unit>26;
                        if(strong)Caption(f.ToString(),x-(f<10?3:f<100?7:10),3,muted);
                        if(strong || t.Unit>=9)dc.DrawLine(strong?major:minor,new(x,Header),new(x,h));
                    }
                    dc.PushClip(new RectangleGeometry(new Rect(NameWidth,0,Math.Max(0,w-NameWidth),h)));
                    for(int i=t.First;i<end;i++){
                        string id=owner.visibleTracks[i];
                        if(!owner.Clip.Tracks.TryGetValue(id,out var keys))continue;
                        Brush colour=owner.Selected.Contains(id)?gold:colours[i%colours.Length];
                        double y=Header+(i-t.First+.5)*HeightPerRow;
                        var pen=new Pen(colour,1.5);
                        for(int k=0;k<keys.Length;k++){
                            var key=keys[k];double x=t.X(key.Frame);
                            if(k+1<keys.Length && key.Ease!=Interpolation.Hold)
                                dc.DrawLine(pen,new(x,y),new(t.X(keys[k+1].Frame),y));
                            if(x<NameWidth || x>w)continue;
                            dc.PushTransform(new TranslateTransform(x,y));
                            if(key.Ease==Interpolation.Hold)dc.DrawRectangle(colour,null,new Rect(-4,-4,8,8));
                            else dc.DrawGeometry(colour,null,keyShape);
                            dc.Pop();
                        }
                    }
                    dc.Pop();dc.Pop();
                }
            }
        }
    }
}
