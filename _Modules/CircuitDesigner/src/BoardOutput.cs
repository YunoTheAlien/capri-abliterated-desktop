namespace CircuitLab
{
    internal partial class Design
    {
        static string XY(Point p) { return Board.Mm(p.X)+" "+Board.Mm(p.Y); }
        static string Offset(Point p,Point origin) { return XY(new Point(p.X-origin.X,p.Y-origin.Y)); }
        string Cu(string layer)
        {
            int i=Layers.IndexOf(layer);
            return i==0?"F.Cu":i==Layers.Count-1?"B.Cu":"In"+i+".Cu";
        }
        public string LayoutFile()
        {
            if(Layers.Count>32 || Layers.Count>1&&Layers.Count%2==1)
                throw new FormatException("Choose an even copper stack up to 32 layers. Single-sided uses a blank back.");
            var check=new BoardCheck(this);
            if(Layers.Count==1&&check.Pads.Values.Any(p=>p.Drill==0&&p.Owner.Land.Back))
                throw new FormatException("Add a back copper layer for bottom surface pads.");
            if(Pcb.Planes.Count>0&&Math.Min(Pcb.Width,Pcb.Height)<=2*Pcb.Edge)
                throw new FormatException("Reduce edge clearance or clear the fill.");
            if(Pcb.Routes.Any(r=>check.Nets[r.A]!=check.Nets[r.B]))
                throw new FormatException("Resolve tracks between different schematic nets first.");
            var output=new StringBuilder();
            Action<string> add=line=>output.AppendLine(line);
            add("(kicad_pcb (version 20211014) (generator neon_circuit)");
            add(" (general (thickness 1.6)) (paper \"A4\")");
            add(" (layers (0 \"F.Cu\" signal)");
            for(int i=1;i<Layers.Count-1;i++)add("  ("+i+" \"In"+i+".Cu\" signal)");
            add("  (31 \"B.Cu\" signal) (34 \"B.Paste\" user) (35 \"F.Paste\" user)");
            add("  (36 \"B.SilkS\" user) (37 \"F.SilkS\" user) (38 \"B.Mask\" user) (39 \"F.Mask\" user)");
            add("  (44 \"Edge.Cuts\" user))");
            add(" (setup (pad_to_mask_clearance 0)) (net 0 \"\")");
            var ids=new Dictionary<string,int>();var names=new Dictionary<string,string>();
            foreach(string key in check.Pads.Keys)
            {
                string net=check.Nets[key];
                if(ids.ContainsKey(net))continue;
                var wire=Wires.FirstOrDefault(w=>check.Nets[w.A]==net&&w.Label!="");
                ids.Add(net,ids.Count+1);
                names[net]=Quote("N"+ids[net]+"_"+(wire==null?key:wire.Label));
                add(" (net "+ids[net]+" "+names[net]+")");
            }
            foreach(var part in Packages)
            {
                var m=part.Land;
                string side=m.Back?"B":"F",silk=Quote(side+".SilkS");
                add(" (footprint "+Quote("Neon:"+m.Style+"_"+part.Pins.Length)+" (layer "+Quote(side+".Cu")+") (at "+XY(m.At)+")");
                string effects=" (effects (font (size 0.85 0.85) (thickness 0.14))"+(m.Back?" (justify mirror)":"")+"))";
                add("  (fp_text reference "+Quote(part.Ref)+" (at "+Offset(Bench.LabelPoint(part),m.At)+") (layer "+silk+")"+(Pcb.Silk?"":" hide")+effects);
                add("  (fp_text value "+Quote((part.Name+" "+part.Info).Trim())+" (at 0 0) (layer "+silk+") hide"+effects);
                if(Pcb.Silk)
                {
                    var sz=m.Body(part.Pins.Length);int w=sz.Width/2,h=sz.Height/2;
                    string style=" (layer "+silk+") (width 0.13))";
                    Func<int,int,string> local=(x,y)=>Offset(m.World(new Point(x,y)),m.At);
                    Action<int,int,int,int> line=(x,y,a,b)=>add("  (fp_line (start "+local(x,y)+") (end "+local(a,b)+")"+style);
                    if(m.Style=="Radial")
                    {
                        add("  (fp_circle (center 0 0) (end "+local(w,0)+")"+style);
                        line(-w-85,-100,-w-15,-100);line(-w-50,-135,-w-50,-65);
                    }
                    else
                    {
                        line(-w,-h,w,-h);line(w,-h,w,h);line(w,h,-w,h);line(-w,h,-w,-h);
                        if(m.Dual||m.Style=="QFP")add("  (fp_circle (center "+local(-w+60,-h+60)+") (end "+local(-w+80,-h+60)+")"+style);
                        if(part.Kind=="D"||part.Kind=="LED")line(w-18,-h,w-18,h);
                    }
                }
                foreach(var p in check.Pads.Values.Where(p=>p.Owner==part))
                {
                    string net=check.Nets[p.Key];
                    string shape=p.Square?"rect":p.W==p.H?"circle":"oval";
                    string mounting=p.Drill>0?"(drill "+Board.Mm(p.Drill)+") (layers \"*.Cu\" \"*.Mask\")":
                        "(layers "+Quote(side+".Cu")+" "+Quote(side+".Paste")+" "+Quote(side+".Mask")+")";
                    add("  (pad "+Quote(p.Number)+(p.Drill>0?" thru_hole ":" smd ")+shape+" (at "+Offset(p.At,m.At)+") (size "+Board.Mm(p.W)+" "+Board.Mm(p.H)+") "+mounting+" (net "+ids[net]+" "+names[net]+"))");
                }
                add(" )");
            }
            foreach(var s in check.Lines)
                add(" (segment (start "+XY(s.A)+") (end "+XY(s.B)+") (width "+Board.Mm(s.Track.Width)+") (layer "+Quote(Cu(s.Layer))+") (net "+ids[check.Nets[s.Track.A]]+"))");
            foreach(var r in Pcb.Routes)foreach(var via in r.Vias())
                add(" (via (at "+XY(via.At)+") (size "+Board.Mm(r.Diameter)+") (drill "+Board.Mm(r.Bore)+") (layers \"F.Cu\" \"B.Cu\") (net "+ids[check.Nets[r.A]]+"))");
            foreach(var zone in Pcb.Planes)
            {
                string net=check.Nets[zone.Value],lo=Board.Mm(Pcb.Edge),x=Board.Mm(Pcb.Width-Pcb.Edge),y=Board.Mm(Pcb.Height-Pcb.Edge);
                add(" (zone (net "+ids[net]+") (net_name "+names[net]+") (layer "+Quote(Cu(zone.Key))+") (hatch edge 0.5)");
                add("  (connect_pads yes (clearance "+Board.Mm(Pcb.Clearance)+")) (min_thickness "+Board.Mm(Pcb.MinWidth)+")");
                add("  (fill yes (thermal_gap 0.3) (thermal_bridge_width 0.3))");
                add("  (polygon (pts (xy "+lo+" "+lo+") (xy "+x+" "+lo+") (xy "+x+" "+y+") (xy "+lo+" "+y+"))))");
            }
            add(" (gr_rect (start 0 0) (end "+Board.Mm(Pcb.Width)+" "+Board.Mm(Pcb.Height)+") (layer \"Edge.Cuts\") (width 0.05) (fill none))");
            add(")");return output.ToString();
        }
    }
    internal partial class Bench
    {
        void ExportBoard()
        {
            try
            {
                CommitField();
                string data=design.LayoutFile();
                if(MessageBox.Show(this,report.Issues.Count+" layout flags. Verify footprints, refill zones and run KiCad DRC before fabrication. Export draft?",
                    "KiCad PCB",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
                string path=Pick(true,"Draft KiCad PCB","kicad_pcb","Designs");
                if(path!=null)File.WriteAllText(path,data,new UTF8Encoding(false));
            }
            catch(Exception ex){Warn(ex.Message);}
        }
    }
}
