using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.Serialization;

namespace CapriDesktop
{
    [DataContract]
    internal sealed class DiveTop
    {
        [DataMember] internal string Kind;
        [DataMember] internal int Turn;
    }

    internal sealed partial class DiveWorld
    {
        internal const string Desk="neoni-desk", OfficeChair="neoni-office-chair", Monitor="neoni-monitor",
            Biscuits="neoni-biscuits", Sink="neoni-sink", DeskPlant="neoni-desk-plant", Espresso="neoni-coffee-machine",
            Reading="neoni-tabletop-books";
        internal static bool TopItem(string kind)
        {
            return kind==Monitor || kind==Biscuits || kind==Sink || kind==DeskPlant || kind==Espresso || kind==Reading ||
                Array.IndexOf(TableDecor,kind)>=0;
        }

        // Split each old two-by-two workstation inside its original footprint.
        // Newly generated rooms have no top items. A saved fixture keeps its
        // equipment as a detachable item when first opened with this build.
        private void SeparateFurniture(bool saved)
        {
            if (S.Tops==null) S.Tops=new Dictionary<int,DiveTop>();
            foreach (int p in new List<int>(S.Pieces.Keys))
            {
                string kind=Kind(p);
                int turn=Turn(p);
                if (kind=="neoni-sink-counter")
                {
                    S.Pieces[p]="neoni-straight-counter";
                    if (saved) S.Tops[p]=new DiveTop {Kind=Sink,Turn=turn};
                    Dirty=true;
                }
                else if (kind.StartsWith("neoni-workstation-"))
                {
                    int face=Array.IndexOf(Faces,kind.Substring("neoni-workstation-".Length));
                    if (face<0) continue;
                    face=(face+turn)%4;
                    int desk=p+(face==1 ? 1 : face==2 ? 100 : 0);
                    int chair=desk-Steps[face];
                    Remove(p);
                    S.Turns[desk]=S.Turns[chair]=face;
                    Put(desk,Desk);
                    Put(chair,OfficeChair);
                    if (saved) S.Tops[desk]=new DiveTop {Kind=Monitor,Turn=face};
                    Dirty=true;
                }
            }
            foreach (var pair in S.Tops)
            {
                DiveTop item=pair.Value;
                if (item==null || !TopItem(item.Kind) || item.Turn<0 || item.Turn>3 || !Supports(pair.Key,item.Kind))
                    throw new System.IO.InvalidDataException("Invalid counter item");
            }
        }

        private bool Supports(int p,string kind)
        {
            int at=At(p);
            string host=Kind(p);
            if (host==Desk) return kind!=Sink;
            if (host=="neoni-corner-counter")
            {
                // The fourth cell in the bounding square is the inside of the L.
                int turn=Turn(at);
                return p!=at+new[]{101,100,0,1}[turn];
            }
            return host==CounterTile || host=="neoni-straight-counter" ||
                   host=="neoni-clinic-reception" || host=="neoni-cafe-service-counter";
        }

        internal bool FitsTop(int p,string kind,int from)
        {
            return CanBuild && Z(p)==Level && TopItem(kind) && Supports(p,kind) &&
                (p==from || !S.Tops.ContainsKey(p));
        }

        internal bool PlaceTop(int p,string kind,int turn,int from=0)
        {
            DiveTop item;
            if (from!=0 && (Z(from)!=Level || !S.Tops.TryGetValue(from,out item) || item.Kind!=kind)) return false;
            if (!FitsTop(p,kind,from))
            {
                Message=S.Tops.ContainsKey(p) ? "That spot is full" :
                    kind==Sink ? "Choose a clear counter" : "Choose a clear desk or counter";
                return false;
            }
            if (from==0 && S.Boards<Cost(kind)) { Message="Saw boards at the workbench"; return false; }
            if (from==0) S.Boards-=Cost(kind);
            else { S.Tops.Remove(from); FixtureChanged(from,kind,false); }
            S.Tops[p]=new DiveTop {Kind=kind,Turn=turn};
            FixtureChanged(p,kind,true);
            Message="Placed "+kind.Substring(6).Replace('-',' ');
            Revision++;
            Dirty=true;
            return true;
        }

        internal bool HasTop(int at)
        {
            foreach (int p in S.Tops.Keys) if (At(p)==at) return true;
            return false;
        }

        private void CarryTops(int from,int to,int turn)
        {
            if (S.Tops.Count==0) return;
            int rotations=(turn-Turn(from)+4)%4;
            var carried=new Dictionary<int,DiveTop>();
            foreach (int tile in Cells(from,Kind(from)))
            {
                DiveTop item;
                if (!S.Tops.TryGetValue(tile,out item)) continue;
                Size size=Foot(Kind(from),Turn(from));
                int x=X(tile)-X(from),y=Y(tile)-Y(from);
                for (int r=0;r<rotations;r++)
                {
                    int next=size.Height-1-y;
                    y=x;
                    x=next;
                    size=new Size(size.Height,size.Width);
                }
                S.Tops.Remove(tile);
                FixtureChanged(tile,item.Kind,false);
                item.Turn=(item.Turn+rotations)%4;
                carried.Add(to+y*100+x,item);
            }
            foreach (var pair in carried)
            {
                S.Tops.Add(pair.Key,pair.Value);
                FixtureChanged(pair.Key,pair.Value.Kind,true);
            }
        }
    }
}
