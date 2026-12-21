namespace CircuitLab
{
    // Illustration boards with generic pin assignments. Both are ordinary editable projects.
    internal partial class Design
    {
        Part Mount(List<Part> lib,string kind,int x,int y,int turn=0,string style=null)
        {
            var p=Place(lib.First(a=>a.Kind==kind),x/4,y/3);
            var m=p.Land;
            if(style!=null)m.Pattern(style);
            m.At=new Point(x,y);m.Turn=turn;m.Placed=true;
            return p;
        }
        CopperRoute LinkPads(Part a,int ai,Part b,int bi,params int[] bends)
        {
            var w=Join(a.Key(ai),b.Key(bi),"");
            var r=Pcb.Begin(w.A,Layers[0]);r.B=w.B;
            for(int i=0;i<bends.Length;i+=2)r.Steps.Add(new Leg(new Point(bends[i],bends[i+1]),r.Layer));
            Pcb.Routes.Add(r);return r;
        }
        public static Design SmallBoard()
        {
            var d=new Design();var lib=Part.Library();
            d.Pcb.Width=3700;d.Pcb.Height=2400;d.Pcb.TraceWidth=38;
            var u=d.Mount(lib,"U",1950,1460,3);
            var c=d.Mount(lib,"C",440,1090,1);
            var led=d.Mount(lib,"LED",3270,1210,1,"Header");
            var a=d.Mount(lib,"R",1400,425,0,"0805");
            var b=d.Mount(lib,"R",2540,425,0,"0805");
            var r=d.Mount(lib,"R",730,2040,0,"0805");
            d.LinkPads(c,0,a,0,762,963,1300,425);
            d.LinkPads(a,1,b,0);
            d.LinkPads(b,1,led,0,2930,425,3400,895,3400,1083);
            d.LinkPads(c,1,u,6,830,1217,1130,917,1661,917);
            d.LinkPads(a,1,u,5,2077,600);
            d.LinkPads(b,0,u,4,2440,970);
            d.LinkPads(led,1,u,3,3000,1337,2497,1841);
            d.LinkPads(r,1,u,0,1029,1841);
            d.LinkPads(r,0,u,7,630,1750,1100,1280,1368,1280);
            return d;
        }
        public static Design Indicators()
        {
            var d=new Design();var lib=Part.Library();
            d.Pcb.Width=5350;d.Pcb.Height=3600;d.Pcb.TraceWidth=35;
            var a=d.Mount(lib,"U",905,1560);
            var b=d.Mount(lib,"U",2200,1560,0,"SOIC");b.Name="SOIC-8";
            var c=d.Mount(lib,"C",905,555);
            var q=d.Mount(lib,"Q",2200,2700);
            var port=d.Mount(lib,"JST",510,2740,1);
            var diode=d.Mount(lib,"D",1270,2740,0,"1206");
            d.LinkPads(c,0,a,0,524,809);
            d.LinkPads(c,1,a,7,1286,809);
            for(int i=0;i<4;i++)
            {
                int x=3060+i*620;
                var r=d.Mount(lib,"R",x,1100,1);
                var led=d.Mount(lib,"LED",x,2070,1,"1206");
                led.Name="Indicator";led.Sheet=led.Mpn="";
                var socket=d.Mount(lib,"JST",x,2980,1);
                d.LinkPads(a,7-i,b,i,1510,1560+(2*i-3)*127);
                d.LinkPads(r,1,led,0);
                d.LinkPads(led,1,socket,0);
                int trunk=2836-i*72,y=1560+(3-2*i)*127/2;
                d.LinkPads(b,4+i,r,0,trunk,y,trunk,422-i*80,x,422-i*80);
                r.Land.LabelX=226;r.Land.LabelY=708;
                led.Land.LabelY=60;
            }
            d.LinkPads(port,0,diode,0,775,2613);
            d.LinkPads(diode,1,q,0);
            d.LinkPads(q,1,b,3,1930,2430);
            return d;
        }
        public static Design Breakout()
        {
            var d=new Design();var lib=Part.Library();
            d.Pcb.Width=d.Pcb.Height=3900;d.Pcb.TraceWidth=24;d.Pcb.Grid=20;
            var u=d.Mount(lib,"IC",1950,1950);
            for(int side=0;side<4;side++)
            {
                int turn=(4-side)%4;
                Func<int,int,Point> at=(x,y)=>{var pt=Land.Rotate(new Point(x,y),turn);pt.Offset(1950,1950);return pt;};
                var center=at(-1630,0);
                var h=d.Mount(lib,"U",center.X,center.Y,(turn+1)%4,"Header");h.Name="Pin strip";
                h.Land.LabelX=side==0?212:side==2?-212:0;
                h.Land.LabelY=side==0||side==2?240:side==3?480:0;
                for(int pin=0;pin<8;pin++)
                {
                    int start=(2*pin-7)*40,end=(2*pin-7)*127;
                    var p=at(-650-Math.Min(pin,7-pin)*92,start);
                    var r=d.LinkPads(u,side*8+pin,h,pin,p.X,p.Y);
                    if(pin%3==1)
                    {
                        var via=at(-1240,end);
                        r.Steps.Add(new Leg(via,d.Layers.Last()));
                    }
                }
            }
            d.Pcb.Planes[d.Layers[0]]=u.Key(0);
            return d;
        }
    }
}
