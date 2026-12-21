using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public enum BrushShape { Platform,Walls,Oval,Ring,Steps,Paint }

public sealed partial class Valley
{
    public readonly record struct BrushCell(Cell At,Tile Before,Tile After,bool Edited);
    // A sketch belongs to one explorer and one live world. It is neither an
    // inventory object nor a permanent collision block.
    public sealed class BrushStroke
    {
        internal BrushStroke(Valley world,ExplorerState actor,List<BrushCell> cells){
            World=world;Actor=actor;Cells=cells.AsReadOnly();
        }
        internal readonly Valley World;
        internal readonly ExplorerState Actor;
        internal bool Committed,Undone;
        internal StructurePrint? Print {get;init;}
        internal bool Creative {get;init;}=true;
        public IReadOnlyList<BrushCell> Cells {get;}
    }
    public static bool BrushMaterial(Tile t)=>t is Grass or Dirt or Stone or Sand or Snow or Ice or Cobble or
        Brick or Flagstone or Planks or Gravel or Shingle or Glass or DirtPath or >=Terracotta and <=PinkTerracotta;
    string? BrushSpace(Cell c,Tile expected,bool edited,ExplorerState[] people){
        if(!Inside(c) || !Inside(c+new Cell(0,1,0)))return "Outside the world";
        if(Lot(c)!=null || Warded(c) || SiteAt(c)!=null || BoundaryAt(c)!=null)return "Keep clear of buildings and wards";
        if(OnTrack(c) || InBelt(c) || TransportBusy(c) || wheelCells.ContainsKey(c))return "Leave the route clear";
        if(Block(c)!=expected || Original(c)!=expected || Touched(c)!=edited)return "The marked ground changed";
        if(people.Any(p=>p.Touches(c)) || Animals.Occupied(c))return "Someone is in the way";
        if(plants.ContainsKey(c) || treeCells.ContainsKey(c) || plants.ContainsKey(c+new Cell(0,1,0)))return "Keep crops and roots clear";
        return null;
    }
    public string? Sketch(ExplorerState[] people,int seat,Cell first,Cell last,BrushShape shape,
        int height,Tile main,Tile fleck,int percent,out BrushStroke? stroke){
        stroke=null;
        if((uint)seat>=people.Length || !people[seat].Creative || people[seat].Held()!=BuilderHammer)return "Equip the Creative hammer";
        if(!Inside(first) || !Inside(last) || first.Y!=last.Y || height is <1 or >8 ||
            !Enum.IsDefined(shape) || !BrushMaterial(main) || !BrushMaterial(fleck) || percent is <0 or >100)
            return "Check the corners and materials";
        if(Math.Abs((long)first.X-last.X)>=24 || Math.Abs((long)first.Z-last.Z)>=24)return "Limit 24 per side";
        int width=Math.Abs(first.X-last.X)+1,depth=Math.Abs(first.Z-last.Z)+1;
        bool paint=shape==BrushShape.Paint;
        if(paint)height=1;
        if(width*depth*height>2048)return "Limit 2048 cells";
        if(shape==BrushShape.Steps && Math.Max(width,depth)<height)return "Allow one block per step";
        var list=new List<BrushCell>();
        bool Oval(int x,int z){
            double a=(2d*x+1-width)/width,b=(2d*z+1-depth)/depth;
            return a*a+b*b<=1;
        }
        for(int i=0;i<width;i++)for(int j=0;j<depth;j++){
            if(shape==BrushShape.Walls && i>0 && j>0 && i<width-1 && j<depth-1)continue;
            if(shape is BrushShape.Oval or BrushShape.Ring){
                if(!Oval(i,j))continue;
                if(shape==BrushShape.Ring && Oval(i-1,j) && Oval(i+1,j) && Oval(i,j-1) && Oval(i,j+1))continue;
            }
            int levels=height;
            if(shape==BrushShape.Steps && height>1){
                int index=width>=depth?i:j;
                levels=1+index*(height-1)/(Math.Max(width,depth)-1);
            }
            for(int k=0;k<levels;k++){
                var c=first+new Cell(Math.Sign(last.X-first.X)*i,k,Math.Sign(last.Z-first.Z)*j);
                var current=Block(c);
                if(paint){
                    if(!BrushMaterial(current) || Block(c+new Cell(0,1,0))!=Air)return "Paint exposed plain blocks only";
                }else if(current!=Air)return "Choose an empty volume";
                bool edited=Touched(c);
                if(BrushSpace(c,current,edited,people) is {} error)return error;
                var item=Profile.Hash(c.X,c.Y,c.Z,6409)*100<percent?fleck:main;
                if(item!=current)list.Add(new(c,current,item,edited));
            }
        }
        if(list.Count==0)return "Already matches";
        stroke=new(this,people[seat],list);
        return null;
    }
    public bool CanUndoStroke(BrushStroke stroke,ExplorerState actor)=>stroke.World==this && stroke.Actor==actor &&
        actor.Creative && stroke.Creative && stroke.Committed && !stroke.Undone;
    public string? ApplyStroke(BrushStroke stroke,ExplorerState[] people,int seat,bool undo=false){
        if(stroke.World!=this || (uint)seat>=people.Length || stroke.Actor!=people[seat] ||
            people[seat].Creative!=stroke.Creative || people[seat].Held()!=BuilderHammer || stroke.Undone || undo!=stroke.Committed ||
            !stroke.Creative && (undo || stroke.Print==null) ||
            !undo && stroke.Print is {} print && !people.Any(p=>p.Prints.Contains(print)))
            return "Sketch is no longer active";
        // Validate the whole footprint before the first write. An intervening
        // player, sale, plant or route must never cause a partial application.
        var marked=undo?stroke.Cells.Select(t=>t.At).ToHashSet():null;
        foreach(var cell in stroke.Cells){
            if(BrushSpace(cell.At,undo?cell.After:cell.Before,undo || cell.Edited,people) is {} error)return error;
            if(cell.Before!=Air && Block(cell.At+new Cell(0,1,0))!=Air)return "The surface is covered";
            if(undo && cell.Before==Air && Block(cell.At+new Cell(0,1,0))!=Air &&
                !marked!.Contains(cell.At+new Cell(0,1,0)))return "Clear the top of the build";
        }
        if(!stroke.Creative){
            var price=stroke.Cells.GroupBy(c=>c.After).ToDictionary(g=>g.Key,g=>g.Count());
            foreach(var (kind,count) in price)
                if(stroke.Actor.Bag.GetValueOrDefault(kind)<count)return $"Need {count} × {kind} in your bag";
            foreach(var (kind,count) in price)stroke.Actor.Spend(kind,count);
            stroke.Actor.Built+=stroke.Cells.Count;
        }
        foreach(var cell in stroke.Cells){
            Set(cell.At,undo?cell.Before:cell.After);
            if(undo && !cell.Edited){
                var group=changes[cell.At.Region];
                group.Remove(cell.At);
                if(group.Count==0)changes.Remove(cell.At.Region);
            }
        }
        if(undo)stroke.Undone=true;
        else stroke.Committed=true;
        return null;
    }
}
