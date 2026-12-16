using System;
using System.Collections.Generic;
using System.Drawing;

namespace CapriDesktop
{
    internal sealed partial class DiveWorld
    {
        internal static bool AreaTool(string kind) { return FloorTile(kind) || Basin(kind) || kind==CounterTile || kind==Soil; }

        internal sealed class AreaPlan
        {
            internal Rectangle Bounds;
            internal readonly HashSet<int> Tiles=new HashSet<int>();
            internal int Cost, Turn;
            internal string Error;
        }

        internal AreaPlan PlanArea(int first,int last,string kind,int turn,bool lift)
        {
            var plan=new AreaPlan { Turn=turn };
            if (!AreaTool(kind) || (!CanBuild && !(Level==3 && kind==Soil)) || Z(first)!=Level || Z(last)!=Level || !Inside(first) || !Inside(last))
            { plan.Error="Stay inside the building area"; return plan; }
            int x=X(last),y=Y(last);
            if (kind==CounterTile && last!=first)
            {
                bool vertical=Math.Abs(y-Y(first))>Math.Abs(x-X(first));
                if (vertical) x=X(first); else y=Y(first);
                plan.Turn=(turn&2)+(vertical ? 1 : 0);
            }
            plan.Bounds=Rectangle.FromLTRB(Math.Min(x,X(first)),Math.Min(y,Y(first)),Math.Max(x,X(first))+1,Math.Max(y,Y(first))+1);
            bool floor=FloorTile(kind);
            for (int j=plan.Bounds.Top;j<plan.Bounds.Bottom;j++)
                for (int i=plan.Bounds.Left;i<plan.Bounds.Right;i++)
                {
                    int p=Cell(Level,i,j);
                    if (Level>=7 && Perimeter(p)) { plan.Error="Keep outside walls clear"; continue; }
                    if (floor)
                    {
                        string old;
                        S.Floors.TryGetValue(p,out old);
                        if (lift || kind=="grass" ? old==null : old==kind) continue;
                        plan.Cost+=lift || kind=="grass" ? -1 : old==null ? 1 : 0;
                    }
                    else if (lift)
                    {
                        if (Kind(p)!=kind) continue;
                        if (S.Tops.ContainsKey(p)) plan.Error="Lift the items on top first";
                        if (Basin(kind) && SwimmerAt(p)) plan.Error="Wait for the swimmer";
                        plan.Cost-=Cost(kind);
                    }
                    else
                    {
                        if (Kind(p)==kind || (kind==Soil && CropTile(Kind(p)))) continue;
                        if (!CanFit(p,kind,plan.Turn,0)) plan.Error="Keep occupied squares and entrances clear";
                        plan.Cost+=Cost(kind);
                    }
                    plan.Tiles.Add(p);
                }
            if (plan.Error==null && plan.Cost>S.Boards) plan.Error="Need "+(plan.Cost-S.Boards)+" more boards";
            return plan;
        }

        internal void BuildArea(int first,int last,string kind,int turn,bool lift)
        {
            // Recheck on release. An edit must leave a route after the entire run.
            AreaPlan plan=PlanArea(first,last,kind,turn,lift);
            if (plan.Error!=null) { Message=plan.Error; return; }
            if (plan.Tiles.Count==0) { Message="No changes"; return; }
            if (!lift && !FloorTile(kind) && !AccessAfter(first,kind,plan.Turn,0,null,plan.Tiles)) return;
            foreach (int p in plan.Tiles)
            {
                if (FloorTile(kind))
                {
                    if (lift || kind=="grass") S.Floors.Remove(p);
                    else S.Floors[p]=kind;
                }
                else if (lift) Remove(p);
                else
                {
                    if (plan.Turn!=0) S.Turns[p]=plan.Turn;
                    Put(p,kind);
                }
            }
            S.Boards-=plan.Cost;
            HouseEdited(first);
            Revision++;
            Dirty=true;
            Message=plan.Tiles.Count+" updated    •    "+S.Boards+" boards left";
        }
    }
}
