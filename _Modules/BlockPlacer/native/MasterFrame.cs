using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shell;

namespace BlockPlacer
{
    // Standalone WPF clients have no DesktopNeon dependency. Match the classic
    // Mainframe palette and frame geometry, leaving resizing and dragging to WPF.
    internal static class MasterFrame
    {
        private static SolidColorBrush Ink(byte r, byte g, byte b) { return new SolidColorBrush(Color.FromRgb(r,g,b)); }
        private static readonly Brush Ground = Ink(10,10,16), Rose = Ink(255,93,102), Hot = Ink(232,66,70);
        private static readonly Brush Faint = Ink(146,130,140), Cyan = Ink(94,240,246);

        internal static Grid Wrap(Window window, FrameworkElement body)
        {
            window.WindowStyle = WindowStyle.None;
            WindowChrome.SetWindowChrome(window, new WindowChrome {
                GlassFrameThickness = new Thickness(0), ResizeBorderThickness = new Thickness(7),
                CaptionHeight = 41, CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false
            });
            var frame = new Grid { Background = Ground };
            var head = new Grid { Height = 48, VerticalAlignment = VerticalAlignment.Top,
                Background = new LinearGradientBrush(Color.FromRgb(54,14,26),Color.FromRgb(36,12,22),90) };
            var title = new TextBlock { FontFamily = new FontFamily("Bahnschrift SemiBold Condensed, Segoe UI"),
                FontSize = 21, Foreground = Rose, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(25,0,118,0), TextTrimming = TextTrimming.CharacterEllipsis };
            title.SetBinding(TextBlock.TextProperty, new Binding("Title") { Source = window });
            head.Children.Add(title);
            head.Children.Add(new Border { Height = 1, Background = Ink(44,122,134),
                VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(7,0,7,0) });
            var keys = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0,0,14,0) };
            WindowChrome.SetIsHitTestVisibleInChrome(keys, true);
            keys.Children.Add(new Caption("Minimize",1,delegate { window.WindowState = WindowState.Minimized; }));
            var larger = new Caption("Maximize",2,delegate {
                window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            });
            window.StateChanged += delegate { larger.NameForReader(window.WindowState == WindowState.Maximized ? "Restore" : "Maximize"); };
            keys.Children.Add(larger);
            keys.Children.Add(new Caption("Close",3,window.Close));
            head.Children.Add(keys);
            frame.Children.Add(head);
            frame.Children.Add(new Border { Margin = new Thickness(7,48,7,7), Child = body, ClipToBounds = true });
            frame.Children.Add(new Rim { IsHitTestVisible = false });
            return frame;
        }

        private sealed class Caption : Button
        {
            private readonly int glyph;
            internal Caption(string name,int symbol,Action action)
            {
                glyph = symbol;
                Width = 32; Height = 28;
                Focusable = false;
                Style = new Style(typeof(Button));
                Template = null;
                NameForReader(name);
                Click += delegate { action(); };
                MouseEnter += delegate { InvalidateVisual(); };
                MouseLeave += delegate { InvalidateVisual(); };
            }
            internal void NameForReader(string name)
            {
                System.Windows.Automation.AutomationProperties.SetName(this,name);
            }
            protected override void OnRender(DrawingContext dc)
            {
                dc.DrawRectangle(IsMouseOver ? Ink(30,20,36) : Brushes.Transparent,null,new Rect(0,0,32,28));
                var pen = new Pen(IsMouseOver ? (glyph == 3 ? Hot : Cyan) : Faint,1.5);
                if (glyph == 1) dc.DrawLine(pen,new Point(11,14),new Point(21,14));
                else if (glyph == 2) dc.DrawRectangle(null,pen,new Rect(11.5,9.5,9,9));
                else
                {
                    dc.DrawLine(pen,new Point(11,9),new Point(21,19));
                    dc.DrawLine(pen,new Point(11,19),new Point(21,9));
                }
            }
        }

        private sealed class Rim : FrameworkElement
        {
            protected override void OnRender(DrawingContext dc)
            {
                double w = ActualWidth-1, h = ActualHeight-1;
                Pen red = new Pen(Hot,2), edge = new Pen(Ink(120,30,44),1);
                Point[] p = { new Point(1,51),new Point(1,17),new Point(17,1),new Point(81,1),
                    new Point(w-6,1),new Point(w,7),new Point(w,h-50),new Point(w,h-16),
                    new Point(w-16,h),new Point(w-80,h),new Point(7,h),new Point(1,h-6) };
                for (int i=0;i<p.Length;i++)
                    dc.DrawLine(i%6<3 ? red : edge,p[i],p[(i+1)%p.Length]);
            }
        }
    }
}
