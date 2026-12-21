namespace NeoniWorld;

sealed partial class Window {
    Yards plots=Yards.Start();
    readonly Stack<Yards> undoPlots=[],redoPlots=[];
    Lot? yard;
    Lot currentPlot=District.Homes.First(h=>h.Owner=="Cherry");
    GardenKind brush=GardenKind.Flowers;
    int turn;
    Planting? moving;
    void CancelMove(){moving=null;gardenNote="";Redraw(false);}
    string gardenNote="";
    string YardPath=>Path.Combine(Personal,"gardens.json");
    void LoadYards(){
        try{if(File.Exists(YardPath))plots=Yards.Decode(File.ReadAllText(YardPath));}
        catch(Exception){gardenNote="Unreadable save";}
    }
    void GardenFile(bool save){
        try{
            if(save)LocalDesign.Write(YardPath,plots);
            else{
                moving=null;
                var restored=Yards.Decode(File.ReadAllText(YardPath));
                undoPlots.Push(plots);redoPlots.Clear();plots=restored;
            }
            gardenNote=save?"All plots saved":"Plots restored";
        }catch(Exception){gardenNote=save?"Cannot save":"No valid save";}
        Redraw(!save);
    }
    void EditGarden(int step=0){
        moving=null;var homes=District.Homes;
        currentPlot=yard=homes[(Array.IndexOf(homes,currentPlot)+step+homes.Length)%homes.Length];
        place=-1;
        s.Message=yard.Owner+"’s garden";
        if(step!=0)gardenNote="";
        Cam.At=new(yard.MidX,.32f,yard.YardZ+4);
        Cam.Angle=yard.North?.135f:PI+.135f;
        Cam.Elevation=1.09f;
        Cam.Span=Max(14,18f*canvas.Height/Math.Max(1,canvas.Width));
        Cam.Set(canvas.Width,canvas.Height);
        Redraw();
    }
    void EndGarden(){
        yard=null;
        Cam.Span=36;Cam.Elevation=.79f;
        Cam.At=new(currentPlot.MidX,1,(currentPlot.MidZ+currentPlot.YardZ+4)*.5f);
        Cam.Set(canvas.Width,canvas.Height);Redraw();
    }
    void PlotHistory(bool undo){
        moving=null;
        if(!(undo?undoPlots:redoPlots).TryPop(out var previousPlots))return;
        (undo?redoPlots:undoPlots).Push(plots);
        var diff=previousPlots.Items.Except(plots.Items).Concat(plots.Items.Except(previousPlots.Items)).FirstOrDefault();
        plots=previousPlots;
        if(diff!=null&&diff.Owner!=yard?.Owner){
            currentPlot=District.Homes.First(h=>h.Owner==diff.Owner);EditGarden();
        }
        gardenNote=undo?"Undone":"Redone";Redraw();
    }
    (int x,int z) HoverTile(){
        var pos=Cam.Plane(prev,.04f);
        return ((int)Floor(pos.X-yard!.YardX),(int)Floor(pos.Y-yard.YardZ));
    }
    void PreviewGarden(){
        gpu!.PlotTint=0;
        if(yard==null||!Cam.Town||!canvas.ClientRectangle.Contains(prev))return;
        var (x,z)=HoverTile();
        if(x<0||x>=12||z<0||z>=8)return;
        var existing=plots.At(yard.Owner!,new(x,z));
        bool pick=brush==GardenKind.Erase||brush==GardenKind.Move&&moving==null;
        Planting p=new(yard.Owner!,x,z,moving?.Kind??brush,turn);
        bool valid=pick?existing!=null:plots.TryEdit(p,moving)!=null;
        if(pick&&existing!=null)p=existing;
        P lower=p.Tile,upper=p.Tile;
        foreach(var tile in p.Cells()){lower=P.Min(lower,tile);upper=P.Max(upper,tile);}
        P corner=new(yard.YardX,yard.YardZ);
        gpu.PlotMin=corner+lower;gpu.PlotMax=corner+upper+P.One;
        gpu.PlotTint=valid?1:-1;
        gpu.AccessTile=p.Kind is GardenKind.Coop or GardenKind.Seat?corner+p.Approach+new P(.5f):new P(-1000);
    }
    void PaintGarden(Point mouse){
        if(yard==null)return;
        prev=mouse;
        var (x,z)=HoverTile();
        if(brush==GardenKind.Move&&moving==null){
            moving=plots.At(yard.Owner!,new(x,z));
            if(moving!=null){turn=moving.Turn;gardenNote="Place "+moving.Kind+"   ·   R to turn";}
            else gardenNote="Pick an occupied tile";
            Redraw(false);return;
        }
        var edited=plots.TryEdit(new(yard.Owner!,x,z,moving?.Kind??brush,turn),moving);
        if(edited==null){
            gardenNote=x<0||x>=12||z<0||z>=8?"Outside plot":brush==GardenKind.Erase?"Empty tile":"Tile or access blocked";
            Redraw(false);return;
        }
        moving=null;undoPlots.Push(plots);redoPlots.Clear();plots=edited;gardenNote="Unsaved edits";Redraw();
    }
    void TurnGarden(){turn=(turn+1)%4;gardenNote=moving==null?"":"Place "+moving.Kind;Redraw(false);}
    bool YardKey(KeyEventArgs e){
        if(e.KeyCode==Keys.Y&&!e.Control){if(yard==null)EditGarden();else EndGarden();return true;}
        if(yard==null)return false;
        switch(e.KeyCode){
            case Keys.Escape:if(moving!=null)CancelMove();else EndGarden();break;
            case Keys.R:TurnGarden();break;
            case Keys.Z when e.Control:PlotHistory(!e.Shift);break;
            case Keys.Y when e.Control:PlotHistory(false);break;
            case Keys.S when e.Control:case Keys.F5:GardenFile(true);break;
            case Keys.F9:GardenFile(false);break;
            case Keys.Delete:moving=null;brush=GardenKind.Erase;Redraw(false);break;
            default:return false;
        }
        return true;
    }
    void YardBar(Strip b,Graphics g,float w){
        Button(b,g,12,15,37,"‹",()=>EditGarden(-1));
        Label(g,currentPlot.Owner+"   ·   12 × 8",new(53,5,170,28),16,Pine,true);
        Label(g,gardenNote==""?"Click a garden tile":gardenNote,new(50,31,173,23),12,Sub,true);
        Button(b,g,225,15,37,"›",()=>EditGarden(1));
        float dx=Min(96,(w-732)/9);
        foreach(var k in Enum.GetValues<GardenKind>())
            Button(b,g,272+(int)k*dx,15,dx-3,k.ToString(),()=>{brush=k;moving=null;gardenNote=k switch {GardenKind.Crops=>"2 × 3   ·   Front left tile",GardenKind.Coop=>"2 × 2   ·   Ramp tile",GardenKind.Move=>"Pick an occupied tile",_=>""};Redraw(false);},brush==k);
        string direction=new[]{"South","East","North","West"}[turn];
        Button(b,g,w-458,15,116,direction+"   ·   R",TurnGarden);
        Button(b,g,w-337,15,59,"Undo",()=>PlotHistory(true));
        Button(b,g,w-274,15,59,"Redo",()=>PlotHistory(false));
        Button(b,g,w-211,15,59,"Load",()=>GardenFile(false));
        Button(b,g,w-148,15,59,"Save",()=>GardenFile(true),true);
        Button(b,g,w-85,15,70,"Done",EndGarden);
    }
}
