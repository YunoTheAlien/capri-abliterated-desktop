using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading.Tasks;

namespace CapriDesktop
{
    // Local Type owns the policy. It applies to new built-in connections, leaving
    // loopback services usable with redirects and the system proxy disabled.
    internal static class NetPolicy
    {
        internal const int Models = 1, Voice = 2, Mail = 4, Web = 8, Mods = 16, Updates = 32,
            Twitch = 64, Remote = 128, Offline = 256;
        private static readonly string[] names = { "models", "voice", "mail", "web", "mods", "updates", "twitch", "remote" };
        private static volatile int mask;
        internal static int Mask { get { return mask; } }
        internal static void Apply(int saved) { mask = saved & 511; }

        private static int Group(string name)
        {
            int index = Array.IndexOf(names, name);
            return index < 0 ? 0 : 1 << index;
        }

        internal static bool Change(string option, int before, out int after)
        {
            after = before;
            if (option == "offline") after |= Offline;
            else if (option == "online") after &= ~Offline;
            else
            {
                string[] parts = option.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length != 2 || Group(parts[1]) == 0) return false;
                if (parts[0] == "block") after |= Group(parts[1]);
                else if (parts[0] == "allow") after &= ~Group(parts[1]);
                else return false;
            }
            return true;
        }

        internal static string Report()
        {
            List<string> off = new List<string>();
            foreach (string name in names) if ((mask & Group(name)) != 0) off.Add(name);
            string state = (mask & Offline) != 0 ? "Offline" : "Online";
            return off.Count == 0 ? state : state + " · blocked " + string.Join(", ", off.ToArray());
        }

        internal static bool Enabled(int group) { return (mask & (Offline | group)) == 0; }

        internal static bool Local(string host)
        {
            if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)) return true;
            IPAddress ip;
            return IPAddress.TryParse(host, out ip) && IPAddress.IsLoopback(ip);
        }

        internal static bool Allowed(int group, string host) { return Enabled(group) || Local(host); }

        internal static void Demand(int group, string host)
        {
            if (!Allowed(group, host)) throw new WebException("Network access disabled.", WebExceptionStatus.RequestCanceled);
        }

        internal static HttpWebRequest Open(int group, string url) { return Open(group, new Uri(url)); }

        internal static HttpWebRequest Open(int group, Uri uri)
        {
            Demand(group, uri.DnsSafeHost);
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(uri);
            if (Local(uri.DnsSafeHost))
            {
                request.AllowAutoRedirect = false;
                request.Proxy = null;
            }
            return request;
        }

#if CHECKS
        internal static void Check(List<string> checks)
        {
            int before = Mask;
            try
            {
                int next;
                if (!Change("block mail", 0, out next) || next != Mail || !Change("offline", next, out next)) throw new Exception("Offline selection failed.");
                Apply(next);
                foreach (string name in names)
                {
                    int group = Group(name);
                    if (Enabled(group) || Allowed(group, "localhost.invalid") || Allowed(group, "192.0.2.8") || Allowed(group, "::"))
                        throw new Exception("Remote destination allowed while offline.");
                    try { Open(group, "https://example.invalid/"); throw new Exception("External request was created."); }
                    catch (WebException error) { if (error.Status != WebExceptionStatus.RequestCanceled) throw; }
                }
                foreach (string address in new[] { "http://localhost/", "http://127.0.0.1/", "http://[::1]/" })
                {
                    HttpWebRequest request = Open(Models, address);
                    if (request.AllowAutoRedirect || request.Proxy != null) throw new Exception("A local request could leave this PC.");
                    request.Abort();
                }
                if (!Change("online", Mask, out next)) throw new Exception("Online selection failed.");
                Apply(next);
                if (Enabled(Mail) || !Enabled(Web) || Change("allow unknown", Mask, out next)
                    || !Change("allow mail", Mask, out next) || next != 0) throw new Exception("Service permissions did not survive offline mode.");
                checks.Add("PASS offline and eight service gates reject external hosts before sending, keep direct loopback and restore prior choices");
            }
            finally { Apply(before); }
        }
#endif
    }

    // Their connection right now: the links that are up, like Ethernet or Wi-Fi, how a few pings to a public address went, and
    // whether web addresses look up.
    internal sealed class NetUse
    {
        internal List<string> Links = new List<string>();
        internal string Pinged;
        internal int Sent, Lost;
        internal long Fastest, Average;
        internal bool? Names;
    }

    // Reads their connection the way they'd check it themselves, a few pings and a name lookup, without changing anything (Lachy).
    internal static class Network
    {
        // Pings the address they gave, or two public ones, the second only when the first never answers, and looks a name up.
        internal static NetUse Read(string address)
        {
            NetUse use = new NetUse();
            use.Links.AddRange(Links());
            if (use.Links.Count == 0 || !NetPolicy.Enabled(NetPolicy.Web)) return use;
            string asked = (address ?? "").Trim();
            Uri site;
            if (asked.Length > 0 && Uri.TryCreate(asked.Contains("://") ? asked : "http://" + asked, UriKind.Absolute, out site)) asked = site.Host;
            // A name is looked up once, for at most 2.5 seconds, before any ping: a ping to a name looks it up again with no time
            // limit of its own, so a DNS server that stopped answering could hold the check up.
            string named = asked.Length > 0 && Uri.CheckHostName(asked) == UriHostNameType.Dns ? asked : "www.google.com";
            IPAddress[] found = Lookup(named);
            use.Names = found != null && found.Length > 0;
            foreach (string host in asked.Length > 0 ? new[] { asked } : new[] { "1.1.1.1", "8.8.8.8" })
            {
                IPAddress target;
                if (!IPAddress.TryParse(host, out target))
                    target = host == named && use.Names == true ? Array.Find(found, one => one.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) ?? found[0] : null;
                use.Pinged = host;
                use.Sent = 0;
                use.Lost = 0;
                long total = 0;
                use.Fastest = 0;
                using (Ping ping = new Ping())
                {
                    // Two lost in a row from the start means nothing's answering there, so it doesn't wait out all four.
                    for (int i = 0; i < 4 && !(i == 2 && use.Lost == 2); i++)
                    {
                        use.Sent++;
                        if (target == null) { use.Lost++; continue; }
                        try
                        {
                            PingReply reply = ping.Send(target, 1000);
                            if (reply == null || reply.Status != IPStatus.Success) { use.Lost++; continue; }
                            total += reply.RoundtripTime;
                            if (use.Fastest == 0 || reply.RoundtripTime < use.Fastest) use.Fastest = reply.RoundtripTime;
                        }
                        catch (Exception) { use.Lost++; }
                    }
                }
                use.Average = use.Sent > use.Lost ? total / (use.Sent - use.Lost) : 0;
                if (use.Lost < use.Sent) break;
            }
            return use;
        }

        // A name's addresses, or null when it doesn't look up within 2.5 seconds.
        private static IPAddress[] Lookup(string name)
        {
            Task<IPAddress[]> lookup = Task.Factory.StartNew(delegate { return Dns.GetHostAddresses(name); });
            try { return lookup.Wait(2500) ? lookup.Result : null; }
            catch (Exception) { return null; }
        }

        // The network links that are up, Ethernet or Wi-Fi, never virtual or VPN ones.
        internal static List<string> Links()
        {
            List<string> links = new List<string>();
            try
            {
                foreach (NetworkInterface link in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (link.OperationalStatus != OperationalStatus.Up) continue;
                    string described = (link.Description + " " + link.Name).ToLowerInvariant();
                    if (described.Contains("virtual") || described.Contains("vpn") || described.Contains("hyper-v") || described.Contains("vmware") || described.Contains("virtualbox") || described.Contains("loopback") || described.Contains("bluetooth")) continue;
                    string kind = link.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : link.NetworkInterfaceType == NetworkInterfaceType.Ethernet || link.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet || link.NetworkInterfaceType == NetworkInterfaceType.FastEthernetT ? "Ethernet" : null;
                    if (kind != null && !links.Contains(kind)) links.Add(kind);
                }
            }
            catch (Exception caughtOne) { CapriDesktop.Brain.Caught(caughtOne); }
            return links;
        }
    }
}
