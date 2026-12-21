using System.Buffers.Binary;
using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public enum GuideAction { Library,Preview,Rotate,Move,Mark,Resume,Remove,Fit,Help,CancelHelp,
    BeginCapture,PickCorner,UndoCorner,EditCopy,TurnDraft,MirrorDraft,ReplaceMaterial,ResetDraft,SaveDraft,DiscardDraft }
public sealed record GuideOrder(GuideAction Action,int Index=0,long Token=0,ConstructionGuide? Saved=null,
    PrintEntry? Entry=null,string? Name=null,Tile From=Air,Tile To=Air);
public sealed record PrintEntry(int Owner,string Name,int Blocks);
public sealed record PrintShelf(int Page,int Total,PrintEntry[] Entries,ConstructionGuide? Saved,bool CanSave)
{
    public const int PageSize=6;
    internal bool Valid()=>Total is >=0 and <=2*StructurePrint.Limit && Page>=0 && Page<=Math.Max(0,Total-1)/PageSize &&
        Entries!=null && Entries.Length==Math.Min(PageSize,Total-Page*PageSize) &&
        Entries.All(p=>p!=null && p.Owner is 0 or 1 && p.Name!=null && Valley.ValidLabel(p.Name) && p.Blocks is >=1 and <=2048) &&
        (Saved==null || Saved.Owner is 0 or 1 && Saved.Name!=null && Valley.ValidLabel(Saved.Name) &&
            Saved.Turn is >=0 and <4 && Valley.Inside(Saved.Origin));
}
public sealed record GuideFrame(long Token,string Name,Cell Origin,int Turn,bool Marked,int Total,
    int Offset,byte[] Blocks,Cell? Assigned,bool Swinging,bool Draft=false)
{
    internal bool Valid()=>Token>0 && Name!=null && Valley.ValidLabel(Name) && Valley.Inside(Origin) &&
        Turn is >=0 and <4 && Total is >=1 and <=2048 && Offset>=0 && Offset<=Total &&
        Blocks is {Length:<=RiversideEdits.Limit} && Blocks.Length%4==0 && Offset+Blocks.Length/4<=Total &&
        (!Draft || !Marked && Turn==0 && Origin==default) && (Assigned is {} at?Marked && Valley.Inside(at):!Swinging);
}

public sealed partial class RiversideDisplay
{
    long guideToken;
    int received;
    StructurePrint? blueprint;
    public StructurePrint? Preview=>blueprint?.Blocks.Length==received?blueprint:null;
    void ShowGuide(GuideFrame? frame){
        if(frame==null){blueprint=null;received=0;return;}
        if(!frame.Valid())throw new InvalidDataException("Invalid construction guide");
        if(blueprint==null || guideToken!=frame.Token){
            guideToken=frame.Token;received=0;
            blueprint=new(frame.Name,new PrintBlock[frame.Total]);
        }
        if(received!=frame.Offset || blueprint.Name!=frame.Name || blueprint.Blocks.Length!=frame.Total)
            throw new InvalidDataException("Interrupted structure preview");
        ReadOnlySpan<byte> data=frame.Blocks;
        if(data.IsEmpty)return;
        for(;data.Length>0;data=data[4..]){
            int p=BinaryPrimitives.ReadUInt16LittleEndian(data);
            blueprint.Blocks[received++]=new(p&31,(p>>5)&31,p>>10,(Tile)BinaryPrimitives.ReadUInt16LittleEndian(data[2..]));
        }
        if(Preview is {} complete && (!complete.Valid() ||
            !Valley.Inside(frame.Origin+complete.Size(frame.Turn)+new Cell(-1,-1,-1))))
            throw new InvalidDataException("Invalid saved structure");
    }
}

public sealed partial class StockRoom
{
    // One session per connection. Only the marked guide survives a pause,
    // a guest handover or a save. Derive placement from the host's aim.
    sealed partial class Building
    {
        static long serial;
        public ConstructionGuide? Guide;
        public ConstructionHelp? Help;
        public long Token;
        public int Offset;
        public string? Note;
        public void Cancel(ExplorerState friend){
            if(Help!=null)friend.ResetPath();
            Help=null;
        }
        public void Close(ExplorerState friend){
            Cancel(friend);Guide=null;Note=null;Capture=null;Original=Draft=null;
        }
        public void Open(ConstructionGuide guide){
            Guide=guide;Token=Interlocked.Increment(ref serial);Offset=0;
        }
        public GuideFrame? Frame(ExplorerState[] players,int seat,int bytes){
            var g=Guide;
            var plan=Draft??g?.Resolve(players);
            if(plan==null)return null;
            var blocks=plan.Blocks;
            int first=Offset;
            int count=Math.Min(blocks.Length-first,bytes/4);
            byte[] data=count==0?[]:new byte[count*4];
            for(int i=0;i<count;i++){
                var b=blocks[Offset++];
                BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(i*4),(ushort)(b.X|(b.Y<<5)|(b.Z<<10)));
                BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(i*4+2),(ushort)b.Kind);
            }
            return new(Token,plan.Name,g?.Origin??default,g?.Turn??0,g!=null && players[seat].Construction==g,
                blocks.Length,first,data,Help?.Part.At,Help?.Swinging==true,Draft!=null);
        }
    }

    bool AdvanceBuilding(int ms){
        var work=seats[0].Input!.Build;
        if(work.Help is not {} task)return false;
        if(task.Advance(world.Land,world.Players,ms,out var issue)){
            work.Cancel(world.Players[1]);
            work.Note=issue??"Block fitted";
            if(world.Players[0].Construction==null){work.Guide=null;work.Note="Structure complete";}
        }
        return true;
    }

    PlayResult BuildGuide(int seat,Controls controls,GuideOrder? order){
        var members=world.Players;var p=members[seat];var land=world.Land;
        var work=controls.Build;
        static PlayResult Fail(string message)=>new(PlayStatus.Blocked,Message:message);
        static PlayResult Done(string? message=null)=>new(PlayStatus.Applied,Message:message);
        if(order==null || !Enum.IsDefined(order.Action))return new(PlayStatus.Invalid);
        if(p.Held()!=BuilderHammer)return Fail("Equip the Builder Hammer.");
        bool Nearby(Cell at)=>Vector3.DistanceSquared(at.Centre,p.Feet)<=32*32;
        var saved=p.Construction;
        if(order.Action is GuideAction.Library or GuideAction.Resume or GuideAction.Preview or GuideAction.EditCopy){
            controls.Kit.Cancel();work.Close(members[1]);
            if(order.Action==GuideAction.Resume){
                if(saved==null || saved.Resolve(members)==null)return Fail("No saved guide.");
                if(!Nearby(saved.Origin))return Fail("Move within 32 blocks of the guide.");
                if(!land.Remaining(members,saved).Any()){p.RemoveGuide();return Done("Structure complete");}
                work.Open(saved);return Done();
            }
            var list=members.SelectMany((owner,i)=>owner.Prints.Select(print=>(Owner:i,Print:print))).ToArray();
            if(order.Action==GuideAction.Library){
                int page=Math.Clamp(order.Index,0,Math.Max(0,list.Length-1)/PrintShelf.PageSize);
                var rows=list.Skip(page*PrintShelf.PageSize).Take(PrintShelf.PageSize)
                    .Select(r=>new PrintEntry(r.Owner,r.Print.Name,r.Print.Blocks.Length)).ToArray();
                return new(PlayStatus.Applied,Shelf:new(page,list.Length,rows,saved,p.Prints.Count<StructurePrint.Limit));
            }
            // Inserting into the host library can move every guest row between clicks.
            int index=order.Entry is {} row?Array.FindIndex(list,r=>r.Owner==row.Owner &&
                r.Print.Name==row.Name && r.Print.Blocks.Length==row.Blocks):order.Index;
            if((uint)index>=list.Length)return Fail("Choose a saved structure.");
            var choice=list[index];
            if(order.Action==GuideAction.EditCopy)return work.Copy(p,choice.Print);
            if(saved!=null)return Fail("Resume or remove the current guide first.");
            if(p.Trace(land) is not {} hit)return Fail("Aim at a nearby building surface.");
            var preview=new ConstructionGuide(choice.Owner,choice.Print.Name,hit.Before,0);
            if(preview.Resolve(members)==null)return Fail("Outside the world.");
            work.Open(preview);
            return Done();
        }
        if(order.Action>=GuideAction.BeginCapture){
            if(order.Action==GuideAction.BeginCapture){
                controls.Kit.Cancel();work.Close(members[1]);
            }
            return work.Edit(land,p,order);
        }
        if(order.Action==GuideAction.Remove && saved!=null && saved==order.Saved){
            work.Close(members[1]);p.RemoveGuide();return Done("Guide removed. Built blocks remain.");
        }
        if(work.Guide is not {} g || order.Token!=work.Token || g.Resolve(members) is not {} plan)
            return Fail("Open the guide again.");
        if(saved==null){
            if(order.Action is GuideAction.Rotate or GuideAction.Move){
                var preview=order.Action==GuideAction.Rotate?g with{Turn=(g.Turn+1)%4}:
                    p.Trace(land) is {} target?g with{Origin=target.Before}:null;
                if(preview?.Resolve(members)==null)return Fail("Aim at a nearby building surface.");
                work.Open(preview);return Done();
            }
            if(order.Action!=GuideAction.Mark || work.Offset<plan.Blocks.Length ||
                !Valley.CanFitFrom(land,p,g.Origin) && p.Trace(land)?.Target!=g.Origin)return Fail("Move closer to the preview.");
            if(land.MarkGuide(members,seat,plan,g.Origin,g.Turn) is {} error)return Fail(error);
            work.Guide=p.Construction;
            return Done("Guide saved");
        }
        if(!ReferenceEquals(saved,g))return Fail("The guide changed.");
        if(order.Action==GuideAction.CancelHelp){
            work.Cancel(members[1]);return Done("Help cancelled");
        }
        bool help=order.Action==GuideAction.Help;
        if(!help && order.Action!=GuideAction.Fit || work.Help!=null)return Fail("Finish the current step first.");
        if(help && (seat!=0 || !CompanionActive))return Fail("Ask a nearby following companion.");
        if(land.NextFit(members,seat,help,out var part) is {} issue){
            if(land.Remaining(members,g).Any())return Fail(issue);
            p.RemoveGuide();work.Close(members[1]);return Done("Structure complete");
        }
        if(help){
            members[1].ResetPath();work.Help=new(g,part);return Done();
        }
        if(land.FitBlock(members,seat,g,part) is {} failure)return Fail(failure);
        if(p.Construction!=null)return Done();
        work.Close(members[1]);return Done("Structure complete");
    }
}
