namespace CircuitLab
{
    // A sketch becomes bounded instructions. It never goes to a shell or a C# compiler.
    internal sealed class Sketch
    {
        public readonly Dictionary<string,double> Out=new Dictionary<string,double>();
        public string Serial="";
        readonly Part board;
        readonly Action settle;
        readonly Solver meter;
        readonly Dictionary<string,double> vars=new Dictionary<string,double>{
            {"HIGH",1},{"LOW",0},{"true",1},{"false",0},{"OUTPUT",1},{"INPUT",0},{"INPUT_PULLUP",2}};
        readonly List<Action> ops=new List<Action>();
        readonly List<string> tokens=new List<string>();
        readonly Dictionary<string,int> funcs=new Dictionary<string,int>();
        readonly Stack<int> calls=new Stack<int>();
        int at,pc,depth,now,wake;
        string Next { get { return at<tokens.Count?tokens[at]:"<end>"; } }
        bool Take(string s) { if(Next!=s)return false; at++; return true; }
        void Need(string s) { if(!Take(s))throw new FormatException("Expected "+s+" near "+Next); }
        string Word()
        {
            if(!Regex.IsMatch(Next,@"^[A-Za-z_]\w*$"))throw new FormatException("Unexpected "+Next);
            return tokens[at++];
        }
        public Sketch(Part p,Solver solver,Action solve)
        {
            board=p; settle=solve; meter=solver;
            vars["LED_BUILTIN"]=p.Kind=="Uno"?13:2;
            for(int i=0;i<6;i++)vars["A"+i]=14+i;
            if(p.Code.Length>16000)throw new FormatException("Sketch too long");
            foreach(Match m in Regex.Matches(p.Code, "///?[^\\r\\n]*|/\\*[\\s\\S]*?\\*/|\\s+|\"[^\"\\r\\n]*\"|\\w+\\.\\d+|\\w+|==|!=|>=|<=|&&|\\|\\||\\+\\+|--|.",RegexOptions.CultureInvariant))
                if(!m.Value.StartsWith("//")&&!m.Value.StartsWith("/*")&&!String.IsNullOrWhiteSpace(m.Value)) tokens.Add(m.Value);
            if(tokens.Count>2048)throw new FormatException("Sketch exceeds 2048 tokens");
            var globals=new List<Action>();
            while(at<tokens.Count)
            {
                if(Take("void"))
                {
                    string f=Word(); Need("("); Take("void"); Need(")");
                    funcs.Add(f,ops.Count); Block();
                    ops.Add(delegate { pc=calls.Count==0?funcs["loop"]:calls.Pop(); });
                }
                else globals.Add(Assignment());
            }
            if(!funcs.ContainsKey("setup")||!funcs.ContainsKey("loop")) throw new FormatException("Missing setup() or loop()");
            foreach(var init in globals)init();
            pc=funcs["setup"];
        }
        public void Tick(int ms)
        {
            now+=ms;
            for(int budget=0;wake<=now && budget<256;budget++)
            {
                int current=pc++;
                ops[current]();
                if(pc==funcs["loop"] && calls.Count==0 && budget>0) break;
            }
        }
        void Enter() { if(++depth>48) throw new FormatException("Too deeply nested"); }
        void Block()
        {
            Enter();
            if(Take("{")) { while(!Take("}")) Statement(); }
            else Statement();
            depth--;
        }
        void Statement()
        {
            if(Take(";"))return;
            bool loop=Take("while"), counted=!loop && Take("for");
            if(loop||counted||Take("if"))
            {
                Need("(");
                if(counted)ops.Add(Assignment());
                int start=ops.Count;
                var test=Expr();
                Action update=null;
                if(counted) { Need(";"); update=Assignment(false); }
                Need(")");
                int skip=0, end=0;
                ops.Add(delegate { if(test()==0)pc=skip; });
                Block();
                if(update!=null)ops.Add(update);
                if(loop||counted)ops.Add(delegate { pc=start; });
                else if(Take("else"))
                {
                    ops.Add(delegate { pc=end; });
                    skip=ops.Count; Block(); end=ops.Count; return;
                }
                skip=ops.Count; return;
            }
            if(at+1>=tokens.Count || (tokens[at+1]!="(" && tokens[at+1]!=".")) { ops.Add(Assignment()); return; }
            string f=Word();
            if(Take(".")) f+="."+Word();
            Need("(");
            if(Take(")"))
            {
                Need(";");
                ops.Add(delegate {
                    if(calls.Count>=32 || !funcs.ContainsKey(f)) throw new FormatException("Unknown or recursive "+f);
                    calls.Push(pc); pc=funcs[f];
                }); return;
            }
            string literal=null;
            Func<double> a=null,b=null;
            if(Next.StartsWith("\"")) literal=tokens[at++].Trim('"');
            else a=Expr();
            if(Take(",")) b=Expr();
            Need(")"); Need(";");
            if(f=="Serial.print"||f=="Serial.println")
            {
                ops.Add(delegate {
                    Serial+=(literal??Part.Num(a()))+(f.EndsWith("ln")?"\r\n":"");
                    if(Serial.Length>2000)Serial=Serial.Substring(1000);
                }); return;
            }
            if(a==null)throw new FormatException("Expected number");
            if(f=="Serial.begin")return;
            if(f=="delay") { ops.Add(delegate { wake=checked(now+Math.Max(0,(int)a())); }); return; }
            if(b==null || (f!="digitalWrite" && f!="pinMode" && f!="analogWrite")) throw new FormatException("Unsupported "+f);
            ops.Add(delegate {
                string pin=Pin(a());
                double val=b();
                if(f=="pinMode" && val==0) { Out.Remove(pin); return; }
                if(board.Kind=="ESP" && new[]{"34","35","36","39"}.Contains(pin)) throw new FormatException("Input only GPIO "+pin);
                if(f=="analogWrite" && board.Kind=="Uno" && !new[]{"3","5","6","9","10","11"}.Contains(pin)) throw new FormatException("No PWM on "+pin);
                Out[pin]=f=="pinMode"?(val==2?-1:0):f=="analogWrite"?Math.Max(0,Math.Min(255,(int)val))/255.0:val==0?0:1;
            });
        }
        string Pin(double n)
        {
            string pin=board.Kind=="Uno" && n>=14?"A"+(n-14):Part.Num(n);
            if(Array.IndexOf(board.Pins,pin)<2) throw new FormatException("Unavailable GPIO "+pin);
            return pin;
        }
        Action Assignment(bool semicolon=true)
        {
            Take("const"); Take("unsigned");
            if(new[]{"long","int","float","bool","byte"}.Contains(Next)) at++;
            string id=Word();
            Func<double> value;
            if(Take("++"))value=()=>Read(id)+1;
            else if(Take("--"))value=()=>Read(id)-1;
            else if(Take("="))value=Expr();
            else if(Next==";")value=()=>0;
            else throw new FormatException("Unsupported "+id+" "+Next);
            if(semicolon)Need(";");
            return delegate { vars[id]=value(); };
        }
        double Read(string name)
        {
            double n;
            if(!vars.TryGetValue(name,out n))throw new FormatException("Unknown "+name);
            return n;
        }
        static readonly string[] precedence={"||","&&","== !=","< > <= >=","+ -","* / %"};
        Func<double> Expr(int level=0)
        {
            Enter();
            Func<double> a;
            if(level<precedence.Length)
            {
                a=Expr(level+1);
                while(precedence[level].Split(' ').Contains(Next))
                {
                    string op=tokens[at++]; var left=a; var right=Expr(level+1);
                    a=()=>Calc(op,left(),right());
                }
            }
            else if(Take("(")) { a=Expr(); Need(")"); }
            else if(Take("!")) { var x=Expr(level); a=()=>x()==0?1:0; }
            else if(Take("-")) { var x=Expr(level); a=()=>-x(); }
            else
            {
                double n;
                if(Double.TryParse(Next,NumberStyles.Float,CultureInfo.InvariantCulture,out n)) { at++; a=()=>n; }
                else
                {
                    string id=Word();
                    if(id=="millis") { Need("(");Need(")");a=()=>now; }
                    else if(id=="digitalRead"||id=="analogRead")
                    {
                        Need("(");var arg=Expr();Need(")");
                        a=delegate {
                            string pin=Pin(arg());
                            if(id=="analogRead" && !(board.Kind=="Uno"?pin.StartsWith("A"):new[]{"36","39","34","35","32","33","25","26","27","14","12","13","4","0","2","15"}.Contains(pin)))
                                throw new FormatException("No ADC on "+pin);
                            settle();
                            string key=board.Ref+"."+pin;
                            if(meter.Floating.Contains(key))throw new FormatException("Floating "+key);
                            double ratio=meter.Volts[key]/board.Value;
                            return id=="digitalRead"?(ratio>=.5?1:0):Math.Round(Math.Max(0,Math.Min(1,ratio))*(board.Kind=="Uno"?1023:4095));
                        };
                    }
                    else a=()=>Read(id);
                }
            }
            depth--; return a;
        }
        static double Calc(string op,double a,double b)
        {
            switch(op)
            {
                case "+":return a+b; case "-":return a-b; case "*":return a*b;
                case "/":if(b==0)throw new DivideByZeroException(); return a/b;
                case "%":if(b==0)throw new DivideByZeroException(); return a%b;
                case "==":return a==b?1:0; case "!=":return a!=b?1:0;
                case ">":return a>b?1:0; case "<":return a<b?1:0;
                case ">=":return a>=b?1:0; case "<=":return a<=b?1:0;
                case "&&":return a!=0&&b!=0?1:0; default:return a!=0||b!=0?1:0;
            }
        }
    }
}
