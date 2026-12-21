namespace CircuitLab
{
    internal class Part
    {
        public string Kind, Name, Ref = "", Sheet = "", Code = "", Mpn = "", Footprint = "", Pads = "";
        public double Value, Tol, Limit, Position = .5;
        public int X, Y, Turn;
        public bool Flip, Closed;
        public string[] Pins;
        public Land Land=new Land();
        public Part Copy() { var copy=(Part)MemberwiseClone();copy.Land=Land.Copy();return copy; }
        public bool PassivePackage { get { return Kind=="U"||Kind=="IC"||Kind=="Q"||Kind=="JST"||Kind=="IO"; } }
        public bool Board { get { return Kind == "Uno" || Kind == "ESP"; } }
        public int Height { get { return Board||PassivePackage ? ((Pins.Length + 1) / 2 + 1) * 20 : Kind == "J" ? 8 : 40; } }
        public int Width { get { return Board||PassivePackage ? 160 : Kind == "J" ? 8 : 80; } }
        public string Unit
        {
            get { return Kind == "C" ? "µF" : Kind == "R" || Kind == "Pot" ? "Ω" : Kind == "SW" || Kind == "J" || PassivePackage ? "" : "V"; }
        }
        public string Info { get { return Unit == "" ? "" : Num(Value) + " " + Unit + (Tol > 0 ? "  ±" + Num(Tol) + "%" : ""); } }
        public string Hint
        {
            get
            {
                switch(Kind)
                {
                    case "J":return "Drop a wire on a trace to branch. Shift-click a junction to select it.";
                    case "R":return "Sets current by the voltage across it divided by resistance.";
                    case "LED":return "A to K. Use a series resistor to limit current.";
                    case "D":return "Conducts from A to K above the forward drop.";
                    case "SW":return "Double-click to open or close the contacts.";
                    case "C":return "Stores charge. Run to see it change over time.";
                    case "Pot":return "Move the slider to set the voltage at W.";
                    case "V":return "The first supply sets the reference when no board is present.";
                    default:return PassivePackage?"Physical footprint only. No simulation model.":"Select to edit the sketch. Pin layout is schematic.";
                }
            }
        }
        public static string Num(double n) { return n.ToString("G6", CultureInfo.InvariantCulture); }
        public string Key(int i) { return Ref + "." + Pins[i]; }
        public Point Local(int i)
        {
            if (Kind == "J") return Point.Empty;
            if (!Board&&!PassivePackage) return i == 2 ? new Point(0,40) : new Point(i == 0 ? -60 : 60,0);
            int half = (Pins.Length + 1) / 2;
            return new Point(i < half ? -100 : 100, -Height/2 + 20 + i % half * 20);
        }
        public Point Pin(int i)
        {
            Point p = Local(i);
            if (Flip) p.X *= -1;
            for (int k=0; k<Turn; k++) p = new Point(-p.Y,p.X);
            return new Point(X+p.X,Y+p.Y);
        }
        public static Part Make(string kind, string name, double value, double tolerance, double limit, string sheet)
        {
            var p = new Part { Kind=kind, Name=name, Value=value, Tol=tolerance, Limit=limit, Sheet=sheet };
            string pins = "1 2";
            switch (kind)
            {
                case "Uno": pins="5V GND A0 A1 A2 A3 A4 A5 0 1 2 3 4 13 12 11 10 9 8 7 6 5"; break;
                case "ESP": pins="3V3 GND 36 39 34 35 32 33 25 26 27 14 12 13 23 22 1 3 21 19 18 5 17 16 4 0 2 15"; break;
                case "V": pins="+ -"; break;
                case "LED": case "D": pins="A K"; break;
                case "Pot": pins="1 3 W"; break;
                case "J": pins="tap"; break;
            }
            p.Pins=pins.Split(' ');
            if(p.PassivePackage)p.Pins=Enumerable.Range(1,kind=="IC"?32:kind=="U"?8:kind=="IO"?16:kind=="Q"?3:2).Select(i=>i.ToString()).ToArray();
            p.Pads=kind=="LED"||kind=="D"?"2 1":kind=="Pot"?"1 3 2":pins;
            if(p.PassivePackage)p.Pads=String.Join(" ",p.Pins);
            p.Land.Pattern(Land.Default(p));
            if(kind=="V")p.Pads="1 2";
            if(kind=="Uno")p.Mpn="A000066";
            if(kind=="D")p.Mpn="1N4007";
            if(name=="Red LED")p.Mpn="WP7113ID";
            if (p.Board) p.Code=Blink(kind=="Uno" ? "13" : "2");
            return p;
        }
        public static string Blink(string pin)
        {
            return "const int led = "+pin+";\r\nvoid setup() { pinMode(led, OUTPUT); }\r\nvoid loop() {\r\n  digitalWrite(led, HIGH); delay(500);\r\n  digitalWrite(led, LOW); delay(500);\r\n}";
        }
        public static List<Part> Library()
        {
            var list = new List<Part> {
                Make("Uno","Arduino Uno R3",5,0,20,"https://docs.arduino.cc/hardware/uno-rev3/"),
                Make("ESP","ESP32 DevKitC V4",3.3,0,0,"https://docs.espressif.com/projects/esp-dev-kits/en/latest/esp32/esp32-devkitc/user_guide.html"),
                Make("V","DC supply",5,0,500,""),
                Make("LED","Red LED",2,0,20,"https://www.kingbrightusa.com/images/catalog/SPEC/WP7113ID.pdf"),
                Make("SW","Pushbutton",0,0,0,""),
                Make("Pot","Potentiometer",10000,20,0,""),
                Make("C","Capacitor",100,20,16,""),
                Make("D","1N4007",.7,0,1000,"https://www.vishay.com/docs/88503/1n4001.pdf"),
                Make("J","Junction",0,0,0,"")
            };
            foreach (double r in new double[]{220,330,470,560,1000,4700,10000,100000,1000000,10000000})
                list.Add(Make("R","Resistor",r,5,.25,"https://yageogroup.com/content/datasheet/asset/file/YAGEO-CFR_DATASHEET"));
            list.Add(Make("LED","Blue LED",3.1,0,20,""));
            list.Add(Make("LED","Green LED",2.2,0,20,""));
            list.Add(Make("U","DIP-8",0,0,0,""));
            list.Add(Make("U","SOIC-8",0,0,0,""));list.Last().Land.Pattern("SOIC");
            list.Add(Make("IC","QFP-32",0,0,0,""));
            list.Add(Make("IO","Header 16",0,0,0,""));
            list.Add(Make("Q","Transistor",0,0,0,""));
            list.Add(Make("JST","Header 2",0,0,0,""));
            foreach(string style in new[]{"0603","0805","1206"})
            {
                var chip=Make("R","Chip "+style,1000,1,.1,"");chip.Land.Pattern(style);list.Add(chip);
            }
            return list;
        }
    }

    internal class Trace
    {
        public string A,B,Label="",Layer;
        public List<Point> Bends = new List<Point>();
        public double Resistance=.01;
    }

    internal partial class Design
    {
        public List<Part> Parts = new List<Part>(), Tray = new List<Part>();
        public List<Trace> Wires = new List<Trace>();
        public List<string> Layers = new List<string>{"Top copper","Bottom copper"};
        public Dictionary<string,Point> Pins()
        {
            var pins=new Dictionary<string,Point>();
            foreach (Part p in Parts) for (int i=0;i<p.Pins.Length;i++) pins.Add(p.Key(i),p.Pin(i));
            return pins;
        }
        public Part Place(Part template,int x,int y)
        {
            var p=template.Copy();
            int i=1;
            do { p.Ref=p.Kind+(i++); } while (Parts.Exists(a=>a.Ref==p.Ref));
            p.X=x; p.Y=y;p.Land.Placed=false;Parts.Add(p);
            return p;
        }
        public Trace Join(string a,string b,string label)
        {
            var w=new Trace{ A=a,B=b,Label=label,Layer=Layers[0] };
            Wires.Add(w); return w;
        }
        public static Design Example(string name)
        {
            var d=new Design();
            if (name=="Blank") return d;
            var lib=Part.Library();
            bool esp=name=="ESP32", pot=name=="Dimmer", button=name=="Button";
            Part u=d.Place(lib[esp?1:0],-220,0);
            string pin=esp?"2":"13";
            int y=u.Pin(Array.IndexOf(u.Pins,pin)).Y;
            var r=d.Place(lib.Find(x=>x.Kind=="R" && x.Value==330),80,y);
            var led=d.Place(lib[3],270,20); led.Turn=1;
            d.Join(u.Ref+"."+pin,r.Key(0),"GPIO "+pin);
            d.Join(r.Key(1),led.Key(0),"LED");
            var g=d.Join(led.Key(1),u.Key(1),"Return");
            g.Bends.AddRange(new[]{new Point(270,180),new Point(-380,180),new Point(-380,u.Pin(1).Y)});
            if (button || pot)
            {
                Part input=d.Place(lib[button?4:5],40,70);
                d.Join(input.Key(0),button?"Uno1.2":"Uno1.5V",button?"Sense":"5V").Bends.AddRange(new[]{new Point(-60,60),new Point(-60,160),new Point(-420,160),new Point(-420,button?u.Pin(10).Y:u.Pin(0).Y)});
                d.Join(input.Key(1),"Uno1.GND","0V").Bends.AddRange(new[]{new Point(100,140),new Point(-360,140),new Point(-360,u.Pin(1).Y)});
                if (button)
                    u.Code="void setup() { pinMode(2, INPUT_PULLUP); pinMode(13, OUTPUT); }\r\nvoid loop() {\r\n  digitalWrite(13, !digitalRead(2));\r\n  delay(20);\r\n}";
                else
                {
                    d.Join(input.Key(2),"Uno1.A0","Wiper").Bends.AddRange(new[]{new Point(40,130),new Point(-350,130),new Point(-350,u.Pin(2).Y)});
                    d.Wires[0].A="Uno1.9"; d.Wires[0].Label="PWM";
                    d.Wires[0].Bends.AddRange(new[]{new Point(-90,-20),new Point(-90,-100)});
                    u.Code="void setup() { pinMode(9, OUTPUT); Serial.begin(9600); }\r\nvoid loop() {\r\n  int level = analogRead(A0);\r\n  analogWrite(9, level / 4);\r\n  Serial.println(level); delay(100);\r\n}";
                }
            }
            return d;
        }

        static string Row(params object[] fields)
        {
            return String.Join("\t",fields.Select(f=>Uri.EscapeDataString(Convert.ToString(f,CultureInfo.InvariantCulture))))+"\n";
        }
        public string Save()
        {
            var s=new StringBuilder("NeonCircuit/1\n");
            foreach (string l in Layers) s.Append(Row("L",l));
            foreach (var p in Parts.Concat(Tray))
                s.Append(Row(Parts.Contains(p)?"P":"T",p.Kind,p.Name,p.Value,p.Tol,p.Limit,p.Sheet,p.Ref,p.X,p.Y,p.Turn,p.Flip,p.Position,p.Closed,p.Code,p.Mpn,p.Footprint,p.Pads,p.Land.Pack()));
            foreach (var w in Wires)
                s.Append(Row("W",w.A,w.B,w.Label,w.Layer,w.Resistance,String.Join(" ",w.Bends.Select(p=>p.X+","+p.Y))));
            SaveBoard(s);return s.ToString();
        }
        public static double Number(string text,double min,double max)
        {
            double v;
            if (!Double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out v) || !(v>=min && v<=max))
                throw new FormatException("Expected "+Part.Num(min)+" to "+Part.Num(max));
            return v;
        }
        static int Coord(string s) { return checked((int)Number(s,-100000,100000)); }
        public static Design Load(string text)
        {
            var d=new Design(); d.Layers.Clear();
            var lib=Part.Library();
            if (!text.StartsWith("NeonCircuit/1\n") || text.Length>2000000) throw new FormatException("Unknown design format");
            foreach (string line in text.Split('\n').Skip(1).Where(l=>l.Length!=0))
            {
                var a=line.Split('\t').Select(Uri.UnescapeDataString).ToArray();
                if (a[0]=="L" && a[1].Trim()!="" && !d.Layers.Contains(a[1])) d.Layers.Add(a[1]);
                else if (a[0]=="P" || a[0]=="T")
                {
                    if (!lib.Exists(x=>x.Kind==a[1]) || !Regex.IsMatch(a[7],@"^[A-Za-z0-9_-]{1,32}$") || a[14].Length>16000 ||
                        a[2].Length>180 || a[6].Length>1024 || a[2].Trim()=="")
                        throw new FormatException("Invalid part");
                    var p=Part.Make(a[1],a[2],Number(a[3],0,1e9),Number(a[4],0,100),Number(a[5],0,1e9),a[6]);
                    if (p.Unit!="" && p.Value<.000001 || p.Board && p.Value!=lib.First(x=>x.Kind==p.Kind).Value) throw new FormatException("Invalid value");
                    p.Ref=a[7]; p.X=Coord(a[8]); p.Y=Coord(a[9]); p.Turn=(int)Number(a[10],0,3);
                    p.Flip=bool.Parse(a[11]); p.Position=Number(a[12],0,1); p.Closed=bool.Parse(a[13]); p.Code=a[14];
                    if(a.Length>=18) { p.Mpn=a[15];p.Footprint=a[16];p.Pads=a[17];CheckPads(p); }
                    if(a.Length>=19)p.Land=Land.Read(a[18],p);
                    (a[0]=="P"?d.Parts:d.Tray).Add(p);
                }
                else if (a[0]=="W")
                {
                    if(a[3].Length>180 || a[6].Length>4096)throw new FormatException("Oversize trace");
                    var w=d.Join(a[1],a[2],a[3]); w.Layer=a[4]; w.Resistance=Number(a[5],.0001,1000);
                    foreach (var pair in a[6].Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries))
                    {
                        var xy=pair.Split(','); w.Bends.Add(new Point(Coord(xy[0]),Coord(xy[1])));
                    }
                }
                else d.ReadBoard(a);
            }
            var pins=d.Pins();
            if (d.Layers.Count==0 || d.Parts.Select(p=>p.Ref).Distinct().Count()!=d.Parts.Count ||
                d.Wires.Any(w=>!pins.ContainsKey(w.A)||!pins.ContainsKey(w.B)||w.A==w.B||!d.Layers.Contains(w.Layer)))
                throw new FormatException("Check layers and connections");
            var pads=d.BoardPads();
            if(d.Pcb.Routes.Any(r=>r.A==r.B||!pads.ContainsKey(r.A)||!pads.ContainsKey(r.B)||!d.Layers.Contains(r.Layer)||r.Steps.Any(v=>!d.Layers.Contains(v.Layer)))||
                d.Pcb.Planes.Any(f=>!d.Layers.Contains(f.Key)||!pads.ContainsKey(f.Value)))throw new FormatException("Check board pads and layers");
            return d;
        }
        internal static void CheckPads(Part p)
        {
            var pads=p.Pads.Split(' ');
            if(pads.Length!=p.Pins.Length || pads.Distinct().Count()!=pads.Length || pads.Any(x=>!Regex.IsMatch(x,@"^[A-Za-z0-9_.+-]+$")))
                throw new FormatException("One unique pad per pin in order "+String.Join(" ",p.Pins));
        }
        static string Quote(string text)
        {
            return "\""+text.Replace("\\","\\\\").Replace("\"","\\\"").Replace("\r"," ").Replace("\n"," ")+"\"";
        }
        // A net is determined by wiring alone. Identical display labels never short two islands.
        public string Netlist()
        {
            var groups=Groups();
            var output=new StringBuilder("(export (version D)\n  (design (source circuit) (tool \"Circuit designer\"))\n  (components\n");
            var nodes=new Dictionary<string,List<string>>();
            int id=0;
            foreach(var p in Parts.Where(p=>p.Kind!="J"))
            {
                CheckPads(p);
                var pads=p.Pads.Split(' ');
                output.AppendLine("    (comp (ref "+p.Ref+") (value "+Quote((p.Name+" "+p.Info).Trim())+") (footprint "+Quote(p.Footprint)+") (libsource (lib Circuit) (part "+p.Kind+")) (sheetpath (names /) (tstamps /)) (tstamp "+(++id).ToString("X8")+"))");
                for(int i=0;i<p.Pins.Length;i++)
                {
                    var group=groups[p.Key(i)];
                    if(!nodes.ContainsKey(group))nodes.Add(group,new List<string>());
                    nodes[group].Add("      (node (ref "+p.Ref+") (pin "+Quote(pads[i])+"))");
                }
            }
            output.AppendLine("  )\n  (libparts)\n  (libraries)\n  (nets");
            int number=0;
            foreach(var n in nodes.Where(n=>n.Value.Count>1))
            {
                var w=Wires.FirstOrDefault(t=>groups[t.A]==n.Key && t.Label!="");
                string name="N"+(++number)+(w==null?"":"_"+w.Label);
                output.AppendLine("    (net (code "+number+") (name "+Quote(name)+")");
                foreach(string item in n.Value)output.AppendLine(item);
                output.AppendLine("    )");
            }
            return output.AppendLine("  )\n)").ToString();
        }
    }
}
