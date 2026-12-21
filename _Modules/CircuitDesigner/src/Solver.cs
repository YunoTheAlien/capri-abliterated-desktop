namespace CircuitLab
{
    // Each branch carries (Va - Vb - emf) / R. Keeping wire resistance explicit
    // makes the current through each parallel path observable.
    internal class Solver
    {
        internal class Branch
        {
            internal int A,B;
            internal double R,E;
            internal bool Diode, On;
            internal string Label;
            internal double Limit;
        }
        public Dictionary<string,double> Volts=new Dictionary<string,double>(), Amps=new Dictionary<string,double>();
        public HashSet<string> Floating=new HashSet<string>();
        public List<string> Warnings=new List<string>();
        readonly Dictionary<string,double> charge=new Dictionary<string,double>();
        readonly Dictionary<string,int> nodes=new Dictionary<string,int>();
        readonly List<Branch> edges=new List<Branch>();
        readonly List<int> grounds=new List<int>();
        double[] v;
        Branch Add(string a,string b,double r,double e,string key)
        {
            var edge=new Branch{A=nodes[a],B=nodes[b],R=r,E=e,Label=key};
            edges.Add(edge); return edge;
        }
        public void Solve(Design d,Dictionary<string,Sketch> chips,double seconds,double tolerance)
        {
            Volts.Clear(); Amps.Clear(); Floating.Clear(); Warnings.Clear();
            nodes.Clear(); edges.Clear(); grounds.Clear();
            if(d.Parts.Any(p=>p.PassivePackage))Warnings.Add("Layout-only parts have no simulation model");
            foreach (string key in d.Pins().Keys) nodes.Add(key,nodes.Count);
            if (nodes.Count>300 || d.Wires.Count>1000) throw new InvalidOperationException("Simple simulation limit reached (300 pins or 1000 wires)");
            foreach (var p in d.Parts)
            {
                string a=p.Key(0), b=p.Kind=="J"?a:p.Key(1);
                double value=Math.Max(1e-8,p.Value*(1+tolerance*p.Tol/100));
                switch (p.Kind)
                {
                    case "V": Add(a,b,.1,value,p.Ref); break;
                    case "R": Add(a,b,value,0,p.Ref); break;
                    case "SW": if (p.Closed) Add(a,b,.05,0,p.Ref); break;
                    case "Pot":
                        Add(a,p.Key(2),Math.Max(.01,value*(1-p.Position)),0,p.Ref);
                        Add(p.Key(2),b,Math.Max(.01,value*p.Position),0,p.Ref+".low"); break;
                    case "C":
                        double prior;
                        if (seconds>0)
                        {
                            charge.TryGetValue(p.Ref,out prior);
                            Add(a,b,seconds/(value*1e-6),prior,p.Ref);
                        }
                        break;
                    case "LED": case "D":
                        Add(a,b,p.Kind=="LED"?10:.1,value,p.Ref).Diode=true; break;
                    case "Uno": case "ESP":
                        grounds.Add(nodes[b]); Add(a,b,.1,value,p.Ref);
                        Sketch chip;
                        if (!chips.TryGetValue(p.Ref,out chip)) break;
                        foreach (var drive in chip.Out)
                        {
                            bool pull=drive.Value<0;
                            Add(p.Ref+"."+drive.Key,b,pull?30000:25,value*(pull?1:drive.Value),p.Ref+"."+drive.Key).Limit=p.Limit;
                        }
                        break;
                }
            }
            if (grounds.Count==0)
            {
                var source=d.Parts.Find(p=>p.Kind=="V");
                if (source!=null) grounds.Add(nodes[source.Key(1)]);
            }
            foreach (var w in d.Wires) Add(w.A,w.B,w.Resistance,0,null);
            int n=nodes.Count;
            v=new double[n];
            for (int pass=0; ;pass++)
            {
                if (pass>24) throw new InvalidOperationException("Diodes did not converge");
                var m=new double[n,n+1];
                foreach (Branch e in edges)
                {
                    double g=e.Diode&&!e.On?1e-10:1/e.R;
                    m[e.A,e.A]+=g; m[e.B,e.B]+=g; m[e.A,e.B]-=g; m[e.B,e.A]-=g;
                    if (!e.Diode||e.On) { m[e.A,n]+=e.E*g; m[e.B,n]-=e.E*g; }
                }
                // Pick a local zero for every disconnected island. Its voltages stay hidden.
                var known=new HashSet<int>(grounds);
                Reach(known);
                Floating.Clear();
                foreach (var key in nodes) if (!known.Contains(key.Value)) Floating.Add(key.Key);
                var refs=new List<int>(grounds);
                for(int i=0;i<n;i++) if(known.Add(i)) { refs.Add(i); Reach(known); }
                foreach(int i in refs)
                {
                    for (int j=0;j<=n;j++) m[i,j]=0;
                    m[i,i]=1;
                }
                for (int i=0;i<n;i++)
                {
                    int pivot=i;
                    for(int j=i+1;j<n;j++) if(Math.Abs(m[j,i])>Math.Abs(m[pivot,i])) pivot=j;
                    if(Math.Abs(m[pivot,i])<1e-14) throw new InvalidOperationException("Unresolved circuit");
                    if(pivot!=i) for(int k=i;k<=n;k++) { double t=m[i,k]; m[i,k]=m[pivot,k]; m[pivot,k]=t; }
                    for (int j=i+1;j<n;j++) if (m[j,i]!=0)
                    {
                        double f=m[j,i]/m[i,i];
                        for (int k=i;k<=n;k++) m[j,k]-=f*m[i,k];
                    }
                }
                for (int i=n-1;i>=0;i--)
                {
                    double t=m[i,n];
                    for(int k=i+1;k<n;k++) t-=m[i,k]*v[k];
                    v[i]=t/m[i,i];
                    if(double.IsNaN(v[i])||double.IsInfinity(v[i])) throw new InvalidOperationException("Unstable circuit");
                }
                bool changed=false;
                foreach (var e in edges) if(e.Diode)
                {
                    bool on=v[e.A]-v[e.B]>e.E+1e-9;
                    if(on!=e.On) { e.On=on; changed=true; }
                }
                if(!changed) break;
            }
            foreach(var node in nodes) Volts[node.Key]=v[node.Value];
            foreach(var e in edges) if(e.Label!=null)
            {
                double current=e.Diode&&!e.On?0:(v[e.A]-v[e.B]-e.E)/e.R;
                Amps[e.Label]=current;
                if(e.Limit>0 && Math.Abs(current)*1000>e.Limit) Warnings.Add(e.Label+" over "+Part.Num(e.Limit)+" mA");
            }
            foreach(var p in d.Parts)
            {
                if(p.Kind=="J") continue;
                double dv=Volts[p.Key(0)]-Volts[p.Key(1)], amp;
                Amps.TryGetValue(p.Ref,out amp);
                if(p.Kind=="C" && seconds>0) charge[p.Ref]=dv;
                if(p.Limit>0 && !p.Board)
                {
                    string limit=p.Kind=="R"?" W":p.Kind=="C"?" V":" mA";
                    double amount=p.Kind=="R"?Math.Abs(dv*amp):p.Kind=="C"?Math.Abs(dv):Math.Abs(amp)*1000;
                    if(amount>p.Limit) Warnings.Add(p.Ref+" over "+Part.Num(p.Limit)+limit);
                }
                if(p.Board) foreach(string pin in p.Pins.Skip(2))
                    if(Volts[p.Ref+"."+pin]>p.Value+.05 || Volts[p.Ref+"."+pin]<-.05) Warnings.Add(p.Ref+"."+pin+" outside logic rails");
                if((p.Kind=="LED" || p.Kind=="D") && dv<-.1) Warnings.Add(p.Ref+" reverse biased");
            }
            if(d.Wires.Any(w=>Floating.Contains(w.A))) Warnings.Add("Floating trace");
        }
        void Reach(HashSet<int> set)
        {
            bool more;
            do
            {
                more=false;
                foreach(var e in edges) if(!e.Diode||e.On)
                {
                    if (set.Contains(e.A)) more|=set.Add(e.B);
                    if (set.Contains(e.B)) more|=set.Add(e.A);
                }
            } while(more);
        }
        public double Current(Trace w) { return (Volts[w.A]-Volts[w.B])/w.Resistance; }
    }
}
