using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32.SafeHandles;
using Page=BlockPlacer.Gameplay.Page;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    // Only a desktop that explicitly launched this copy can address its invited companion.
    static (Guid Session,int Desktop)? TakeCompanionSession(){
        const string session="DESKTOPNEON_COMPANION_SESSION",pid="DESKTOPNEON_COMPANION_PID";
        var key=Environment.GetEnvironmentVariable(session);
        var owner=Environment.GetEnvironmentVariable(pid);
        Environment.SetEnvironmentVariable(session,null);
        Environment.SetEnvironmentVariable(pid,null);
        if(Guid.TryParseExact(key,"N",out var id) && id!=Guid.Empty && key!.Length==32 &&
            int.TryParse(owner,NumberStyles.None,CultureInfo.InvariantCulture,out int parent) &&
            parent>0 && parent!=Environment.ProcessId)return (id,parent);
        return null;
    }

    [DllImport("kernel32.dll")]
    static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe,out uint id);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool GetNamedPipeClientComputerName(SafePipeHandle pipe,StringBuilder name,uint capacity);
    [DllImport("kernel32.dll")]
    static extern bool PeekNamedPipe(SafePipeHandle pipe,IntPtr data,uint length,IntPtr read,out uint pending,IntPtr left);
    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();

    static bool LocalDesktop(NamedPipeServerStream pipe,int desktop){
        // A local pipe has no remote client name. Windows reports ERROR_PIPE_LOCAL.
        // A computer name (including a matching name) is not proof of a local connection.
        const int pipeLocal=229;
        if(!GetNamedPipeClientProcessId(pipe.SafePipeHandle,out uint pid) || pid!=desktop)return false;
        var host=new StringBuilder(256);
        return !GetNamedPipeClientComputerName(pipe.SafePipeHandle,host,(uint)host.Capacity) &&
            Marshal.GetLastPInvokeError()==pipeLocal;
    }

    bool SoloRiverside=>Shared==null && journey!=null && !Land.CrystalZone && !Land.Flat &&
        !reviewYard && !practice && !stationTest && Mainline==0 && !RailTrial && !FlatTour;

    void AttachCompanion((Guid Session,int Desktop) invite){
        if(reviewYard || practice || stationTest || Mainline!=0 || RailTrial || FlatTour)return;
        var closed=new CancellationTokenSource();
        Deactivated+=(_,_)=>aimOffer.Clear();
        Closed+=(_,_)=>{closed.Cancel();CancelTreeHelp();};
        _=Task.Run(async ()=>{
            try{
                using var desktop=Process.GetProcessById(invite.Desktop);
                using var game=Process.GetCurrentProcess();
                if(desktop.SessionId!=game.SessionId || desktop.StartTime>game.StartTime || desktop.HasExited)return;
                string address="DesktopNeon.Companion."+invite.Session.ToString("N")+"."+Environment.ProcessId;
                using var stop=CancellationTokenSource.CreateLinkedTokenSource(closed.Token);
                var exit=desktop.WaitForExitAsync(stop.Token);
                var listen=CompanionLoop(address,desktop,stop.Token);
                await Task.WhenAny(exit,listen);
                stop.Cancel();
                await listen;
            }catch(Exception e) when(e is IOException or OperationCanceledException or UnauthorizedAccessException
                or Win32Exception or InvalidOperationException or ArgumentException){
                // A lost desktop or unavailable pipe ends only this optional link.
            }finally{
                if(!closed.IsCancellationRequested)_=Dispatcher.InvokeAsync(CancelTreeHelp);
            }
        });
    }

    async Task CompanionLoop(string address,Process desktop,CancellationToken stop){
        while(!stop.IsCancellationRequested){
            using var pipe=new NamedPipeServerStream(address,PipeDirection.InOut,1,PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
            await pipe.WaitForConnectionAsync(stop);
            using var request=CancellationTokenSource.CreateLinkedTokenSource(stop);
            request.CancelAfter(1500);
            try{
                if(!LocalDesktop(pipe,desktop.Id))continue;
                var token=request.Token;
                string verb=await ReadCompanionLine(pipe,token);
                // Do not run an order abandoned in the dispatcher queue or a second line.
                var answer=await Dispatcher.InvokeAsync(()=>
                    !token.IsCancellationRequested && !desktop.HasExited &&
                    PeekNamedPipe(pipe.SafePipeHandle,IntPtr.Zero,0,IntPtr.Zero,out uint pending,IntPtr.Zero) && pending==0
                    ? CompanionReply(verb) : "",
                    DispatcherPriority.Background,token);
                var bytes=Encoding.UTF8.GetBytes(answer+"\n");
                await pipe.WriteAsync(bytes.Length<=1000?bytes:"\n"u8.ToArray(),token);
            }catch(Exception e) when(e is IOException or OperationCanceledException){
                // One broken or slow request does not own the next connection.
            }
        }
    }

    static async Task<string> ReadCompanionLine(Stream stream,CancellationToken token){
        var bytes=new byte[64];
        for(int n=0;n<bytes.Length;n++){
            if(await stream.ReadAsync(bytes.AsMemory(n,1),token)!=1)return "";
            if(bytes[n]=='\n')return Encoding.ASCII.GetString(bytes,0,n>0 && bytes[n-1]=='\r'?n-1:n);
            if(bytes[n]!='\r' && bytes[n]!='@' && bytes[n]!='_' && (bytes[n]<'0' || bytes[n]>'9') &&
                (bytes[n]<'a' || bytes[n]>'z'))return "";
        }
        return "";
    }

    readonly BlockPlacer.Gameplay.TreeHelp.AimOffer aimOffer=new();

    static string CompanionPhrases(string aimedVerb)=>
        "\tchop=chop/cut a tree|chop/cut down a tree|chop/cut a tree down|chop some wood"+
        "\t"+aimedVerb+"=cut/chop that/this tree|cut/chop down that/this tree|cut/chop that/this tree down"+
        "\tgather=collect/gather/get wood/logs|collect/gather/get some wood/logs"+
        "\tpickup=pick up the wood/logs|pick up wood/logs|collect the wood/logs"+
        "\twait=wait/stay here|stay put|stop following me"+
        "\tfollow=follow me|come with me|start following me"+
        "\tstopcut=stop chopping|stop cutting wood\tcancel=cancel the task|stop working"+
        "\tstatus=how is the tree coming along|did you collect the wood|did you cut the tree down";

    // Run on the game dispatcher. No window events, scripts or arbitrary commands.
    internal string CompanionReply(string verb){
        if(!IsActive || !IsVisible || !IsEnabled || State!=(Page.Play,true) || !SoloRiverside ||
            GetForegroundWindow()!=new WindowInteropHelper(this).Handle)return "";
        int split=verb.IndexOf('@');
        if(split>=0){
            if(treeOrder==Guid.Empty || verb[(split+1)..]!=treeOrder.ToString("N"))return "";
            verb=verb[..split];
        }
        bool pointed=verb=="target" || verb.StartsWith("target_",StringComparison.Ordinal);
        if(pointed && verb!="target" && verb.Length!=23)return "";
        if(!pointed && verb!="look" && verb!="status")aimOffer.Clear();
        if(verb is "demo" or "practice" or "recall" or "revise" or "reject"){
            if(split<0 || !CanTeachTree)return "";
            return TeachTree(verb);
        }
        if(!pointed && verb is not ("look" or "status" or "chop" or "gather" or "pickup" or "wait" or "follow" or "stopcut" or "cancel" or "forget"))return "";
        if(NeonSeat)return "away\tYou are playing as me in Riverside.";
        if(!Partner.Joined)return "away\tI haven't joined you in Riverside.";
        bool other=gardenHelp!=null || assignment!=null;
        if(verb=="forget")return other || TreeHelpActive || previousTree==null && treeWork is not {HasExample:true}?
            "":TeachTree(verb);
        bool busy=other || TreeHelpActive;
        string Mode()=>Partner.WaitHere?"wait":"idle";
        string Work()=>assignment!=null?"I am helping with construction.":"I am watering the garden.";
        string Tree(string fact){
            // Only the accepted order and a still-current stalled result may
            // share the opaque ID. No save, map coordinates or spoken text.
            bool stalled=CanTeachTree;
            if(stalled && treeWork!.HasExample)fact=ExampleStatus;
            else if(stalled && treeWork!.NeedsNewPosition)fact=CorrectionStatus;
            string state=TreeHelpActive?"busy":TreeHelpCompleted?"done":stalled?"stalled":"blocked";
            return state+"\t"+fact+(TreeHelpActive || stalled?"\t@work="+treeOrder.ToString("N"):"");
        }
        if(verb is "look" or "status"){
            string result=other?"busy\t"+Work():TreeHelpStatus is {} note?Tree(note):
                Partner.WaitHere?"wait\tI am waiting here in Riverside.":"idle\tI am following you in Riverside.";
            if(verb=="status")return result;
            string aimedVerb="target";
            if(!busy && TreePlay())aimedVerb=aimOffer.Advertise(journey!,Environment.TickCount64);
            else aimOffer.Clear();
            return result+CompanionPhrases(aimedVerb)+(other?"":TreeOptions());
        }
        if(pointed || verb is "chop" or "gather" or "pickup"){
            if(pointed){
                // Consume the advertisement before touching a prior order or a tool.
                bool same=aimOffer.Take(journey!,verb,Environment.TickCount64);
                if(!busy && (!TreePlay() || !same))
                    return "blocked\tPlease keep pointing at the trunk you mean and ask me again.";
            }
            if(other)return "busy\t"+Work();
            if(TreeHelpActive){
                if(verb is "gather" or "pickup")treeWork!.CollectAfterCut();
                return Tree(TreeHelpStatus!);
            }
            ClearTreeHelpResult();
            string reply=RequestTreeHelp(pointed,verb is "gather" or "pickup",verb=="pickup");
            return Tree(reply);
        }
        if((verb=="cancel" || verb=="stopcut") && !busy && treeWork is {Stalled:true}){
            ClearTreeHelpResult();
            return Mode()+"\tI closed the unfinished tree task.";
        }
        if(verb=="stopcut"){
            if(!TreeHelpActive)return other?"busy\t"+Work():Mode()+"\tI am not chopping.";
            CancelTreeHelp();
            return Mode()+"\t"+TreeHelpStatus;
        }
        if(verb=="follow" && busy)return "busy\t"+(other?Work():TreeHelpStatus);
        if(verb=="cancel" && !busy)return Mode()+"\tI have no active task to cancel.";
        if(busy){
            CancelTreeHelp();
            CancelGarden();
            if(assignment!=null){CancelHelp();RefreshGuide();}
            OutdoorAim();
        }
        ClearTreeHelpResult();
        if(verb=="cancel")return Mode()+"\tI stopped working on that task.";
        bool wait=verb=="wait";
        if(Partner.WaitHere!=wait){
            Partner.ResetPath();Partner.WaitHere=wait;
            Changed();OutdoorAim();
        }
        return wait?"wait\tI am waiting here.":"idle\tI am following you.";
    }
}
