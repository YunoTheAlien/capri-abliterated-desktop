using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        internal sealed partial class DiveWindow
        {
            private bool timberOpen;

            internal static string SendTown(DiveSave data)
            {
                return String.Join("|","TR1",data.Coins,data.Timber,data.Stone,data.Ore,data.Boards,
                    data.Bars,data.Seeds,data.Forged,data.TimberRoad ?? "");
            }

            internal static void ReceiveTown(DiveSave data,string packet)
            {
                string[] a=packet.Split('|');
                if (a.Length!=9 || a[0]!="TR1" || a[8].Length>2000000) throw new InvalidDataException();
                int[] values=new int[7];
                for (int i=0;i<7;i++)
                    if (!Int32.TryParse(a[i+1],out values[i]) || values[i]<0) throw new InvalidDataException();
                string town=Encoding.UTF8.GetString(Convert.FromBase64String(a[8]));
                if (!town.StartsWith("{\"Version\":1,",StringComparison.Ordinal) || !town.EndsWith("}",StringComparison.Ordinal))
                    throw new InvalidDataException();
                data.Coins=values[0]; data.Timber=values[1]; data.Stone=values[2]; data.Ore=values[3];
                data.Boards=values[4]; data.Bars=values[5]; data.Seeds=values[6]; data.TimberRoad=a[8];
            }

            // A locally bundled companion process gets only the shared balances
            // and its own chapter. It has no save path and cannot replace Dive.
            private async void OpenTimberRoad(bool house)
            {
                string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Neoni");
                string exe=Path.Combine(folder,house ? "NeoniHouse.exe" : "NeoniTown.exe");
                if (!File.Exists(exe)) { Notice(house ? "Neoni House unavailable." : "Neoni Town unavailable."); return; }
                Release();
                timberOpen=true;
                Enabled=false;
                try
                {
                    world.Save();
                    string sent=SendTown(s);
                    var start=new ProcessStartInfo(exe,"--dive-link") {
                        WorkingDirectory=folder,UseShellExecute=false,RedirectStandardInput=true,
                        RedirectStandardOutput=true,CreateNoWindow=true };
                    using (var child=Process.Start(start))
                    {
                        await child.StandardInput.WriteLineAsync(sent);
                        string packet;
                        while ((packet=await child.StandardOutput.ReadLineAsync())!=null)
                        {
                            if (IsDisposed || Disposing || SendTown(s)!=sent)
                            {
                                child.StandardInput.WriteLine("stale");
                                continue;
                            }
                            var before=new DiveSave { Coins=s.Coins,Timber=s.Timber,Stone=s.Stone,
                                Ore=s.Ore,Boards=s.Boards,Bars=s.Bars,Seeds=s.Seeds,TimberRoad=s.TimberRoad };
                            try
                            {
                                ReceiveTown(s,packet);
                                world.Dirty=true;
                                world.Save();
                            }
                            catch (Exception error)
                            {
                                s.Coins=before.Coins; s.Timber=before.Timber; s.Stone=before.Stone; s.Ore=before.Ore;
                                s.Boards=before.Boards; s.Bars=before.Bars; s.Seeds=before.Seeds; s.TimberRoad=before.TimberRoad;
                                world.Dirty=true;
                                SaveError(error);
                                child.StandardInput.WriteLine("failed");
                                continue;
                            }
                            sent=SendTown(s);
                            child.StandardInput.WriteLine("saved");
                        }
                        await System.Threading.Tasks.Task.Run(delegate { child.WaitForExit(); });
                        if (!IsDisposed && child.ExitCode!=0) Notice("Timber Road closed unexpectedly. Last saved day kept.");
                    }
                }
                catch (Exception error)
                {
                    if (!IsDisposed) { SaveError(error); Notice("Could not connect to Timber Road."); }
                }
                finally
                {
                    timberOpen=false;
                    if (!IsDisposed && !Disposing) { Enabled=true; lastFrame=clock.ElapsedMilliseconds; Invalidate(); }
                }
            }
        }
    }
}
