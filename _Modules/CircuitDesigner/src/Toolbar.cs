namespace CircuitLab
{
    internal partial class Bench
    {
        readonly Bitmap resistorArt=ReadResistor();
        static Bitmap ReadResistor()
        {
            using(var bytes=new MemoryStream(Convert.FromBase64String(Art.Resistor)))
            using(var picture=new Bitmap(bytes))return new Bitmap(picture);
        }

        Button ViewKey(string name,int x,bool physical)
        {
            var button=TextKey(bar,"",x,12,35,()=>SetPictures(physical));
            button.AccessibleName=name;
            tips.SetToolTip(button,physical?"Component pictures   P":"Circuit symbols   P");
            button.Paint+=delegate(object sender,PaintEventArgs e){
                var g=e.Graphics;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                if(physical)
                {
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode=PixelOffsetMode.Half;
                    g.DrawImage(resistorArt,2,11,31,13);
                }
                else
                {
                    Color stroke=button.ForeColor;
                    Line(g,stroke,1.8f,4,17,8,17,11,12,15,22,19,12,23,22,26,17,30,17);
                    Dot(g,stroke,4,17,2);Dot(g,stroke,30,17,2);
                }
            };
            return button;
        }

        enum ToolArt { Parts,Nets,Rotate,Flip,Meter,Fit,Sketch,Stop }

        Button ArtKey(Control root,ToolArt icon,string hint,int x,int y,Action click)
        {
            var button=TextKey(root,"",x,y,35,click);
            button.AccessibleName=hint;tips.SetToolTip(button,hint);
            button.Paint+=delegate(object sender,PaintEventArgs e){
                var g=e.Graphics;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                Color c=button.Enabled?ink.Text:ink.Dim,accent=button.Enabled?ink.Active:ink.Dim;
                switch(icon)
                {
                    case ToolArt.Stop:
                        Box(g,ink.Warn,10,10,15,15);
                        break;
                    case ToolArt.Parts:
                        for(int row=9;row<=25;row+=8)
                        {
                            Box(g,accent,5,row-2,5,4);
                            Line(g,c,2,13,row,row==9?29:20,row);
                        }
                        ExportArrow(g,accent);
                        break;
                    case ToolArt.Nets:
                        Line(g,c,2,7,8,16,8,16,18,7,18,7,27);
                        Line(g,c,2,16,13,27,13,27,7);
                        Dot(g,accent,7,8,3);Dot(g,accent,7,27,3);Dot(g,accent,27,7,3);
                        Dot(g,accent,16,13,2.5f);ExportArrow(g,accent);
                        break;
                    case ToolArt.Rotate:
                        using(var pen=new Pen(accent,2))g.DrawArc(pen,6,6,23,23,110,224);
                        Line(g,accent,2,22,12,29,15,30,8);
                        Box(g,c,15,11,5,12);
                        Line(g,c,1.5f,17,8,17,25);
                        break;
                    case ToolArt.Flip:
                        for(int i=5;i<31;i+=6)Line(g,ink.Dim,1,17,i,17,i+2);
                        Line(g,c,2,5,26,13,9,13,26,5,26);
                        Line(g,accent,2,29,26,21,9,21,26,29,26);
                        break;
                    case ToolArt.Meter:
                        var trace=probes?ink.Live:ink.Dim;
                        Line(g,trace,2,5,22,10,22,14,9,21,27,25,16,30,16);
                        Dot(g,c,5,22,2.4f);Dot(g,c,30,16,2.4f);
                        break;
                    case ToolArt.Fit:
                        foreach(int a in new[]{-1,1})foreach(int b in new[]{-1,1})
                            Line(g,c,2,17+a*6,17+b*11,17+a*11,17+b*11,17+a*11,17+b*6);
                        Box(g,accent,11,14,12,6);
                        break;
                    case ToolArt.Sketch:
                        Line(g,c,2,12,10,5,17,12,24);
                        Line(g,c,2,23,10,30,17,23,24);
                        Line(g,accent,2,20,7,15,27);
                        break;
                }
            };
            return button;
        }
        static void ExportArrow(Graphics g,Color c)
        {
            Line(g,c,2,27,18,27,29);
            Line(g,c,2,23,25,27,29,31,25);
        }
    }
}
