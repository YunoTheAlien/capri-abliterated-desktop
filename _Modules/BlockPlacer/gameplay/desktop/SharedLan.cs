using System.Net;
using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal sealed partial class SharedWindow
    {
        internal RiversideInvite? NetworkInvitation=>server?.LanInvitation;
        void LanChoices(){
            try{LanChoices(RiversideHost.LanAddresses().ToArray());}
            catch(NetworkInformationException){Message("Couldn’t read this PC’s network addresses.");}
        }
        internal void LanChoices(IPAddress[] addresses){
            var body=new StackPanel{Width=410};
            body.Children.Add(SectionBand("HOST ON LAN","One guest"));
            void Explain(string line){
                var text=Text(line,14,muted);
                text.TextWrapping=TextWrapping.Wrap;text.Margin=new Thickness(5,6,5,8);
                body.Children.Add(text);
            }
            Explain("Choose this PC’s address on a trusted private network. Selecting an address starts LAN play for this world.");
            if(addresses.Length==0)Explain("No private IPv4 address found. Connect to your network or use a local guest window.");
            foreach(var address in addresses)body.Children.Add(ButtonFor("Start on "+address,()=>StartLan(address)));
            Explain("Copy the LAN invitation and share it privately. Anyone with the invitation can take the guest seat when it’s free. Stop LAN play to disconnect that guest and expire the invitation.");
            body.Children.Add(ButtonFor("Back",()=>Menu()));
            shade.Child=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=Plate(body,12),Margin=new Thickness(16)};
        }
        void StartLan(IPAddress address){
            if(ending || server==null || server.LanInvitation!=null)return;
            try{
                server.OpenLan(address);
                Menu("LAN play is on. Send the LAN invitation privately to your guest.");
            }catch(Exception e) when(ConnectionError(e) || e is NetworkInformationException or ArgumentException or InvalidOperationException){
                Menu("Couldn’t open this address. Check the network and try again.");
            }
        }
        async void StopLan(){
            if(server==null || ending)return;
            try{
                await server.CloseLan();
                if(!ending)Menu("LAN play stopped. The LAN invitation has expired.");
            }catch(Exception e) when(ConnectionError(e)){
                if(!ending)Menu("LAN connection closed. Check the guest seat before inviting another player.");
            }
        }
    }
}
