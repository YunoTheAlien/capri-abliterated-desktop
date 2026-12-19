using System.Numerics;
using System.Windows;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal CraftWork? ActiveWork {get;private set;}
    readonly ModelVisual3D piece=new();
    readonly AxisAngleRotation3D turn=new(new(0,1,0),0);
    Vector3 bench=default;
    bool onAnvil;
    bool pressingWork;
    int lastHeat;

    void DiscardBatch(){
        CloseDetail();
        if(ActiveWork==null)return;
        if(ActiveWork.Station is Cell pos && Land.RestingPart(pos)==ActiveWork)TerrainView.ShowRestingPart(pos);
        TerrainView.View.Children.Remove(piece);
        contactModel.Content=null;piece.Content=null;ActiveWork=null;pressingWork=false;
        strike.Width=0;
    }

    // Older saves may still have an unfinished workpiece on an anvil.
    void ResumeOrder(){
        if(ActiveWork is not {} w || !w.Accessible())return;
        if(!w.StockReady()){Notice("Missing materials");return;}
        w.Cancel();
        if(Walker.CraftAt(Land,w.Product,w.Count,w.NearbyFirst,w.Choices)){
            Changed();Navigate(ActionId.Resume);
        }else Notice("Check the work surface");
    }
    void SelectWorkTool(CraftWork w){
        var tool=w.RequiredTool;
        if(tool!=Air && Walker.Held()!=tool && Walker.Bag.GetValueOrDefault(tool)>0)Walker.Equip(tool);
    }
    void PauseWork(){
        CloseDetail();
        StopWork();down.Clear();
        Send(ActionId.Home);Rebuild();
    }

    static string WorkStatus(CraftWork w){
        string action=w.Task switch{
            Operation.Sand=>"Pack sand",Operation.File=>"Remove burrs",
            Operation.Cut=>"Cut teeth",_=>w.Task.ToString()
        };
        string heat=w.Hot?(w.Heat>0?$"  ·  {(w.Heat+999)/1000} s":"  ·  Cold"):"";
        return $"{action}  {w.Required-w.Remaining} / {w.Required}{heat}";
    }
    void ShowWork(CraftWork w){
        if(w.Complete){
            targetLabel.Text=$"{Label(w.Product)} ×{w.Count}   ·   In pack";
            targetLabel.Inlines.InsertBefore(targetLabel.Inlines.FirstInline!,
                new System.Windows.Documents.InlineUIContainer(BuildArt(w.Product,26)){BaselineAlignment=BaselineAlignment.Center});
            strike.Width=185;return;
        }
        string hot=w.Hot?$"   ·   {keys["collect"]} Reheat":"";
        string tool=w.RequiredTool==Air?w.StationTool:Label(w.RequiredTool);
        if(w.Task==Operation.File && w.Product!=CastGear)tool="File";
        if(w.RequiredTool!=Air && Walker.Held()!=w.RequiredTool)tool="Equip "+tool;
        targetLabel.Text=$"{Label(w.Product)} ×{w.Count}   ·   {tool}   ·   {WorkStatus(w)}{hot}   ·   {Gesture(w)}";
        targetLabel.Visibility=Visibility.Visible;
        strike.Width=185d*(w.Required-w.Remaining)/w.Required;
    }
    // Preserve the actual inventory meshes, including moving jaws and translucent layers.
    Model3D FinishedPiece(Tile item,Model3D stock){
        var group=new Model3DGroup();
        if(LandView.IsTool(item)){
            var tool=LandView.Tool(item);
            group.Children.Add(tool.Body);
            if(tool.Jaw!=null)group.Children.Add(tool.Jaw);
            var orientation=new Matrix3D();
            if(ExplorerState.LoadOf(item)==Tile.Air)orientation.Rotate(new System.Windows.Media.Media3D.Quaternion(new(1,0,0),-90));
            orientation.Rotate(new System.Windows.Media.Media3D.Quaternion(new(0,1,0),90));
            group.Transform=new MatrixTransform3D(orientation);
        }else if(BuildArt(item,64) is System.Windows.Controls.Viewport3D view){
            foreach(var child in view.Children.OfType<ModelVisual3D>())
                if(child.Content is Model3D model and not Light)group.Children.Add(model);
        }
        if(item is BlankBoard or MagiChip or GraphicsCard or IronGear or CastGear or WoodGear)
            group.Transform=new RotateTransform3D(new AxisAngleRotation3D(new(1,0,0),-90));
        var b=group.Bounds;
        if(b.IsEmpty)return stock;
        double extent=Math.Max(b.SizeX,Math.Max(b.SizeY,b.SizeZ));
        double size=Math.Clamp(Math.Max(stock.Bounds.SizeX,stock.Bounds.SizeZ),.6,item==ComputerCase?.65:.94)/extent;
        var move=new Transform3DGroup();
        move.Children.Add(new TranslateTransform3D(-b.X-b.SizeX/2,-b.Y,-b.Z-b.SizeZ/2));
        move.Children.Add(new ScaleTransform3D(size,size,size));
        return new Model3DGroup{Children={group},Transform=move};
    }
    void RefreshPiece(CraftWork w){
        var model=LandView.WorkModel(w);
        if(w.Complete && w.Product is not (IronChisel or IronPick or Tile.Pick or Hatchet or FlintPickHead or FlintAxeHead)){turn.Angle=0;model=FinishedPiece(w.Product,model);}
        piece.Content=model;
        onAnvil=w.Station is Cell pos && Land.Block(pos)==Anvil;
        sine=onAnvil?.65:.43;
        contactModel.Content=w.Complete?null:model;
        grinding=w.Product is CastGear or IronChisel;
        scale=w.Product switch{
            WoodGear=>.60,CastGear=>.52,IronChisel=>.8,IronGear when onAnvil=>.46,
            _ when onAnvil=>.44,_ when w.Task==Operation.Solder=>.79,_=>1
        };
        origin=grinding?new(bench.X+2.5/32,bench.Y,bench.Z+(w.Product==CastGear?19.7:17.7)/32)
            :new(bench.X+(onAnvil?2d/32:0),bench.Y+.001-scale*model.Bounds.Y,bench.Z);
        // Shift the blank behind the table vice throughout the cut and reveal.
        if(w.Product==WoodGear)origin-=new Vector3D(0,0,2.8/32);
        if(w.Complete && w.Product==CastGear)origin+=new Vector3D(0,0,6d/32);
        var m=new Transform3DGroup();
        m.Children.Add(new RotateTransform3D(turn));
        m.Children.Add(new ScaleTransform3D(scale,scale,scale));
        stockPosition=new TranslateTransform3D(origin.X,origin.Y,origin.Z);
        m.Children.Add(stockPosition);
        piece.Transform=m;
        lastHeat=LandView.HeatLevel(w);
        AlignPart(w);
        if(CraftRunning){FrameDetail();ShowWork(w);}
    }
    void AdvanceCraft(int ms){
        if(!CraftRunning || ActiveWork is not {} w)return;
        if(w.Complete){AdvanceTool(w,ms);return;}
        int seconds=(w.Heat+999)/1000;
        w.Advance(ms);
        if(w.Task==Operation.Rivet)turn.Angle=w.Time*.012%360;
        if(w.Hot && lastHeat!=LandView.HeatLevel(w))RefreshPiece(w);
        else if(w.Hot && seconds!=(w.Heat+999)/1000)ShowWork(w);
        AdvanceTool(w,ms);
    }
    internal Vector3 WorkPoint(int index){
        var p=SitePoint(ActiveWork!,index);
        return new((float)(origin.X+p.X*scale/32),(float)(origin.Y+p.Y*scale/32),(float)(origin.Z+p.Z*scale/32));
    }
}
