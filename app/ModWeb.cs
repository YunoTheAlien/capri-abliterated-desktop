#if !CROSS
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace DesktopNeon
{
    // A mod's own page (API 24): its web folder's files through WebView2, JSON messages to and from the mod, every other
    // address blocked and logged, no way out to the network, and no object of hers given to the page.
    internal sealed partial class Companion
    {
        private sealed partial class ModHost : INeonWeb
        {
            INeonWeb INeonHost.Web { get { Need("web"); return this; } }

            internal Action webClosed;

            // The page's folder: web inside the mod's data folder.
            internal string WebFolder { get { string web = Path.Combine(Folder, "web"); Directory.CreateDirectory(web); return web; } }

            void INeonWeb.Open(string title, string page, Action<string> heard)
            {
                string shown = Clean(string.IsNullOrWhiteSpace(title) ? name : title, 40);
                string start = ModWeb.PagePath(page);
                if (start == null) throw new ArgumentException("A page is a file in the mod's web folder, like index.html.");
                if (!ModWeb.Has(WebFolder, start))
                {
                    Brain.Log("mod " + id, -1, "Its page " + start + " isn't in its web folder, so it didn't open.");
                    neonApp.OnWindow(delegate
                    {
                        Mod mod = neonApp.ModList.All.Find(one => one.File.Id == id);
                        if (mod == null || !mod.On) return;
                        neonApp.ModList.SwitchOff(mod, ModWeb.Missing);
                        if (!neonApp.mainframe.IsDisposed) neonApp.mainframe.ModsChanged();
                    });
                    return;
                }
                neonApp.OnWindow(delegate
                {
                    if (over || neonApp.mainframe.IsDisposed) return;
                    neonApp.mainframe.OpenModWeb(id, shown, WebFolder, Path.Combine(Folder, "webview2"), start,
                        delegate(string json) { if (over || heard == null) return; try { heard(json); } catch (Exception error) { Failed(error); } },
                        delegate { Action closing = webClosed; if (!over && closing != null) try { closing(); } catch (Exception error) { Failed(error); } });
                });
            }

            void INeonWeb.Send(string json)
            {
                if (string.IsNullOrWhiteSpace(json)) throw new ArgumentException("Send takes JSON, like {\"say\":\"hi\"}.");
                neonApp.OnWindow(delegate { if (!over && !neonApp.mainframe.IsDisposed) neonApp.mainframe.SendModWeb(id, json); });
            }

            bool INeonWeb.IsOpen { get { return !neonApp.mainframe.IsDisposed && neonApp.mainframe.ModWebOpen(id); } }

            void INeonWeb.Close() { neonApp.OnWindow(delegate { if (!neonApp.mainframe.IsDisposed) neonApp.mainframe.CloseModWeb(id); }); }

            event Action INeonWeb.Closed { add { webClosed += value; } remove { webClosed -= value; } }
        }
    }

    internal static class ModWeb
    {
        // The one address a mod's page is served from; nothing else is reached.
        internal const string Host = "mod.local";

        // Why a page mod went off when its page wasn't downloaded with it.
        internal const string Missing = "its page wasn't downloaded with it. Get it again from Browse mods";

        // Every address a mod's page tried and was refused, newest last, for her log and the checks.
        internal static readonly List<string> Refused = new List<string>();

        // A page inside the web folder: forward slashes, no way above it, or null.
        internal static string PagePath(string page)
        {
            string asked = (page ?? "index.html").Trim().Replace('\\', '/').TrimStart('/');
            if (asked.Length == 0) asked = "index.html";
            foreach (string part in asked.Split('/')) if (part.Length == 0 || part == "." || part == "..") return null;
            return asked.IndexOfAny(new[] { ':', '?', '#' }) >= 0 ? null : asked;
        }

        // A file of the page's, as a path inside its web folder, or null when it asks for anything else.
        internal static string PathOf(Uri asked)
        {
            if (asked == null || asked.Scheme != "https" || !string.Equals(asked.Host, Host, StringComparison.OrdinalIgnoreCase)) return null;
            return PagePath(Uri.UnescapeDataString(asked.AbsolutePath));
        }

        // A page kept whole in its zip, web.zip beside the web folder, as the Mods page installs it: read from the zip, never
        // unpacked, so an install writes one file. Details moved to external AV file.
        internal static string ZipOf(string web) { return Path.GetFullPath(web).TrimEnd(Path.DirectorySeparatorChar) + ".zip"; }

        // Cache entry offsets by archive path, size and timestamp. Open the archive for each
        // requested file on demand. Large picture packs stay on disk and updates can
        // replace them between reads.
        private sealed class Spot { internal long Header, Stored, Length; internal bool Deflated; }
        private sealed class Packed { internal DateTime Written; internal long Size; internal Dictionary<string, Spot> Entries; }
        private static readonly Dictionary<string, Packed> PackedPages = new Dictionary<string, Packed>(StringComparer.OrdinalIgnoreCase);
        private const long LargestEntry = 64L * 1024 * 1024;

        private static Packed PackedPage(string web)
        {
            string zip = ZipOf(web);
            FileInfo file = new FileInfo(zip);
            lock (PackedPages)
            {
                Packed kept;
                if (!file.Exists) { PackedPages.Remove(zip); return null; }
                if (PackedPages.TryGetValue(zip, out kept) && kept.Written == file.LastWriteTimeUtc && kept.Size == file.Length) return kept;
                try { kept = new Packed { Written = file.LastWriteTimeUtc, Size = file.Length, Entries = Listed(zip) }; }
                catch (IOException) { return null; }
                catch (InvalidDataException) { return null; }
                catch (UnauthorizedAccessException) { return null; }
                PackedPages[zip] = kept;
                return kept;
            }
        }

        private static FileStream OpenZip(string zip) { return new FileStream(zip, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete); }

        private static void Fill(Stream from, byte[] into, int count)
        {
            for (int got = 0, read; got < count; got += read)
                if ((read = from.Read(into, got, count - got)) <= 0) throw new InvalidDataException("The zip ends early.");
        }

        private static int Short(byte[] b, int at) { return b[at] | b[at + 1] << 8; }
        private static long Long(byte[] b, int at) { return (uint)(b[at] | b[at + 1] << 8 | b[at + 2] << 16 | b[at + 3] << 24); }

        // The zip's own list at its end: each file's name, where its header is, and its packed and full sizes. Stored and
        // deflated files only; a zip64 or locked one is not read.
        private static Dictionary<string, Spot> Listed(string zip)
        {
            Dictionary<string, Spot> entries = new Dictionary<string, Spot>(StringComparer.Ordinal);
            using (FileStream file = OpenZip(zip))
            {
                long length = file.Length;
                int tail = (int)Math.Min(length, 22 + 65535);
                byte[] end = new byte[tail];
                file.Seek(length - tail, SeekOrigin.Begin);
                Fill(file, end, tail);
                int at = -1;
                for (int i = tail - 22; i >= 0 && at < 0; i--)
                    if (end[i] == 0x50 && end[i + 1] == 0x4b && end[i + 2] == 5 && end[i + 3] == 6) at = i;
                if (at < 0) throw new InvalidDataException("The zip has no list.");
                int count = Short(end, at + 10);
                long size = Long(end, at + 12), start = Long(end, at + 16);
                if (count == 0xFFFF || size >= 0xFFFFFFFFL || start >= 0xFFFFFFFFL || start + size > length || size > 64L * 1024 * 1024)
                    throw new InvalidDataException("The zip's list can't be read.");
                byte[] list = new byte[size];
                file.Seek(start, SeekOrigin.Begin);
                Fill(file, list, (int)size);
                int p = 0;
                for (int n = 0; n < count; n++)
                {
                    if (p + 46 > list.Length || Long(list, p) != 0x02014b50L) throw new InvalidDataException("The zip's list is damaged.");
                    int flags = Short(list, p + 8), method = Short(list, p + 10), named = Short(list, p + 28);
                    long stored = Long(list, p + 20), full = Long(list, p + 24), header = Long(list, p + 42);
                    if (p + 46 + named > list.Length) throw new InvalidDataException("The zip's list is damaged.");
                    string name = System.Text.Encoding.UTF8.GetString(list, p + 46, named).Replace('\\', '/');
                    p += 46 + named + Short(list, p + 30) + Short(list, p + 32);
                    if ((method != 0 && method != 8) || (flags & 1) != 0 || stored >= 0xFFFFFFFFL || full >= 0xFFFFFFFFL || header >= 0xFFFFFFFFL || full > LargestEntry) continue;
                    if (!name.EndsWith("/", StringComparison.Ordinal) && PagePath(name) == name)
                        entries[name] = new Spot { Header = header, Stored = stored, Length = full, Deflated = method == 8 };
                }
            }
            return entries;
        }

        // One file out of the zip on disk, found by its header.
        private static byte[] Unpack(string zip, Spot spot)
        {
            using (FileStream file = OpenZip(zip))
            {
                byte[] head = new byte[30];
                file.Seek(spot.Header, SeekOrigin.Begin);
                Fill(file, head, 30);
                if (Long(head, 0) != 0x04034b50L) throw new InvalidDataException("A file's header in the zip is damaged.");
                long data = spot.Header + 30 + Short(head, 26) + Short(head, 28);
                if (data + spot.Stored > file.Length) throw new InvalidDataException("A file in the zip runs past its end.");
                file.Seek(data, SeekOrigin.Begin);
                byte[] body = new byte[spot.Length];
                if (!spot.Deflated) { if (spot.Stored != spot.Length) throw new InvalidDataException("A stored file's sizes differ."); Fill(file, body, body.Length); }
                else using (System.IO.Compression.DeflateStream inflate = new System.IO.Compression.DeflateStream(file, System.IO.Compression.CompressionMode.Decompress, true))
                    Fill(inflate, body, body.Length);
                return body;
            }
        }

        // Drops the zip read for this page, so a new install is read again even at the same time and size.
        internal static void Forget(string web) { lock (PackedPages) PackedPages.Remove(ZipOf(web)); }

        // A loose file inside the web folder (older installs, and pages a mod writes itself), or null.
        private static string Loose(string web, string path)
        {
            string root = Path.GetFullPath(web).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar)));
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(full) ? full : null;
        }

        // Whether the page has this file: loose in its web folder, or in its web.zip.
        internal static bool Has(string web, string path)
        {
            if (path == null) return false;
            if (Loose(web, path) != null) return true;
            Packed page = PackedPage(web);
            return page != null && page.Entries.ContainsKey(path);
        }

        // The archive may contain several versions of the food list.
        internal static string[] FoodLists(string art)
        {
            Packed page = PackedPage(art);
            List<string> lists = new List<string>();
            if (page != null)
                foreach (string name in page.Entries.Keys)
                    if (name.StartsWith("items-", StringComparison.Ordinal) && name.EndsWith(".txt", StringComparison.Ordinal)
                        && name.IndexOf('/') < 0) lists.Add(name);
            return lists.ToArray();
        }

        internal static byte[] Read(string web, string path)
        {
            if (path == null) return null;
            string loose = Loose(web, path);
            if (loose != null) { try { return File.ReadAllBytes(loose); } catch (IOException) { return null; } }
            Packed page = PackedPage(web);
            Spot spot;
            if (page == null || !page.Entries.TryGetValue(path, out spot)) return null;
            try { return Unpack(ZipOf(web), spot); }
            catch (IOException) { return null; }
            catch (InvalidDataException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        internal static string TypeOf(string file)
        {
            switch (Path.GetExtension(file).ToLowerInvariant())
            {
                case ".html": case ".htm": return "text/html; charset=utf-8";
                case ".js": case ".mjs": return "text/javascript; charset=utf-8";
                case ".wasm": return "application/wasm";
                case ".glb": return "model/gltf-binary";
                case ".gltf": return "model/gltf+json";
                case ".css": return "text/css; charset=utf-8";
                case ".json": return "application/json; charset=utf-8";
                case ".png": return "image/png";
                case ".jpg": case ".jpeg": return "image/jpeg";
                case ".webp": return "image/webp";
                case ".svg": return "image/svg+xml";
                case ".gif": return "image/gif";
                case ".woff2": return "font/woff2";
                case ".mp3": return "audio/mpeg";
                case ".ogg": return "audio/ogg";
                case ".wav": return "audio/wav";
                default: return "application/octet-stream";
            }
        }

        // Its own folder and nothing else, whatever the page writes: scripts, styles, pictures, fonts, sockets and frames.
        internal const string Policy = "default-src 'self' data: blob:; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; media-src 'self' data: blob:; font-src 'self' data:; connect-src 'self'; frame-src 'none'; object-src 'none'; worker-src 'self' blob:; form-action 'none'; base-uri 'self'; report-uri /" + Reports;

        // Where the page's browser tells of what its rules stopped, so that is logged as well.
        internal const string Reports = "__refused";

        // Its browser's way out: every request through a proxy that isn't there, so a page or anything in it never reaches
        // the network or her own servers on this PC, and no media traffic leaves outside it.
        internal const string NoWayOut = "--proxy-server=http://127.0.0.1:9 --proxy-bypass-list=<-loopback> --force-webrtc-ip-handling-policy=disable_non_proxied_udp";

        internal static void Refuse(string id, string what, string address)
        {
            string line = id + ": " + what + " " + (address ?? "").Split('?')[0];
            lock (Refused) { Refused.Add(line); if (Refused.Count > 200) Refused.RemoveAt(0); }
            Brain.Log("mod " + id, -1, "Its page tried to reach outside its own folder and was refused: " + what + " " + (address ?? "").Split('?')[0] + ".");
        }

#if WEBVIEW2
        // The page in its view: its own browser in data, every request answered from web or refused, the bridge JSON only.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Control Show(Control into, string id, string web, string data, string page, Action<string> heard, Action shown, Action<string> failed)
        {
            Microsoft.Web.WebView2.WinForms.WebView2 view = new Microsoft.Web.WebView2.WinForms.WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Neon.Ground };
            into.Controls.Add(view);
            view.NavigationCompleted += delegate(object sender, Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs done)
            {
                if (done.IsSuccess) { if (shown != null) shown(); return; }
                if (failed != null) failed("the page didn't load (" + done.WebErrorStatus + ")");
            };
            // In a test run the page is told so, and keeps its hands off the real mouse.
            Start(view, id, web, data, "https://" + Host + "/" + page + (Displays.Test ? "?checks=1" : ""), heard, failed);
            return view;
        }

        private static async void Start(Microsoft.Web.WebView2.WinForms.WebView2 view, string id, string web, string data, string address, Action<string> heard, Action<string> failed)
        {
            try
            {
                Microsoft.Web.WebView2.Core.CoreWebView2EnvironmentOptions options = new Microsoft.Web.WebView2.Core.CoreWebView2EnvironmentOptions { AdditionalBrowserArguments = NoWayOut };
                Microsoft.Web.WebView2.Core.CoreWebView2Environment environment = await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(null, data, options);
                await view.EnsureCoreWebView2Async(environment);
                Microsoft.Web.WebView2.Core.CoreWebView2 core = view.CoreWebView2;
                Microsoft.Web.WebView2.Core.CoreWebView2Settings settings = core.Settings;
                settings.AreDevToolsEnabled = false;
                settings.AreHostObjectsAllowed = false;
                settings.IsWebMessageEnabled = true;
                settings.IsPasswordAutosaveEnabled = false;
                settings.IsGeneralAutofillEnabled = false;
                settings.AreBrowserAcceleratorKeysEnabled = false;
                settings.AreDefaultContextMenusEnabled = false;
                settings.IsStatusBarEnabled = false;
                settings.IsZoomControlEnabled = false;
                settings.IsSwipeNavigationEnabled = false;
                core.NewWindowRequested += delegate(object sender, Microsoft.Web.WebView2.Core.CoreWebView2NewWindowRequestedEventArgs asked) { asked.Handled = true; Refuse(id, "a new window", asked.Uri); };
                core.NavigationStarting += delegate(object sender, Microsoft.Web.WebView2.Core.CoreWebView2NavigationStartingEventArgs going) { if (!Own(going.Uri)) { going.Cancel = true; Refuse(id, "going to", going.Uri); } };
                core.FrameNavigationStarting += delegate(object sender, Microsoft.Web.WebView2.Core.CoreWebView2NavigationStartingEventArgs going) { if (!Own(going.Uri)) { going.Cancel = true; Refuse(id, "a frame of", going.Uri); } };
                core.DownloadStarting += delegate(object sender, Microsoft.Web.WebView2.Core.CoreWebView2DownloadStartingEventArgs down) { down.Cancel = true; Refuse(id, "a download of", down.DownloadOperation.Uri); };
                core.PermissionRequested += delegate(object sender, Microsoft.Web.WebView2.Core.CoreWebView2PermissionRequestedEventArgs wants) { wants.State = Microsoft.Web.WebView2.Core.CoreWebView2PermissionState.Deny; Refuse(id, "the " + wants.PermissionKind + " permission for", wants.Uri); };
                core.LaunchingExternalUriScheme += delegate(object sender, Microsoft.Web.WebView2.Core.CoreWebView2LaunchingExternalUriSchemeEventArgs launch) { launch.Cancel = true; Refuse(id, "an app link", launch.Uri); };
                core.AddWebResourceRequestedFilter("*", Microsoft.Web.WebView2.Core.CoreWebView2WebResourceContext.All);
                core.WebResourceRequested += delegate(object sender, Microsoft.Web.WebView2.Core.CoreWebView2WebResourceRequestedEventArgs request)
                {
                    Uri asked;
                    string file = Uri.TryCreate(request.Request.Uri, UriKind.Absolute, out asked) ? PathOf(asked) : null;
                    if (asked != null && Own(asked.AbsoluteUri) && asked.AbsolutePath == "/" + Reports)
                    {
                        Refuse(id, "blocked by its page's rules:", Blocked(request.Request.Content));
                        request.Response = environment.CreateWebResourceResponse(null, 204, "No Content", "");
                        return;
                    }
                    if (file != null)
                    {
                        byte[] bytes = Read(web, file);
                        if (bytes != null)
                        {
                            request.Response = environment.CreateWebResourceResponse(new MemoryStream(bytes), 200, "OK", "Content-Type: " + TypeOf(file) + "\r\nContent-Security-Policy: " + Policy + "\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff");
                            return;
                        }
                    }
                    bool own = asked != null && Own(asked.AbsoluteUri);
                    request.Response = environment.CreateWebResourceResponse(null, own ? 404 : 403, own ? "Not Found" : "Blocked", "");
                    if (!own) Refuse(id, "loading", request.Request.Uri);
                };
                // Whatever the page posts arrives as JSON; the mod gets nothing else of it.
                core.WebMessageReceived += delegate(object sender, Microsoft.Web.WebView2.Core.CoreWebView2WebMessageReceivedEventArgs message)
                {
                    if (!Own(message.Source)) { Refuse(id, "a message from", message.Source); return; }
                    if (heard != null) heard(message.WebMessageAsJson);
                };
                view.Source = new Uri(address);
            }
            catch (Exception caughtOne)
            {
                Brain.Caught(caughtOne);
                if (failed != null) failed("WebView2 couldn't start: " + caughtOne.Message);
            }
        }

        // The address a rules report names, from its JSON.
        private static string Blocked(Stream report)
        {
            if (report == null) return "something";
            try
            {
                using (StreamReader read = new StreamReader(report))
                {
                    System.Text.RegularExpressions.Match named = System.Text.RegularExpressions.Regex.Match(read.ReadToEnd(), @"""blocked-uri""\s*:\s*""([^""]*)""");
                    return named.Success ? named.Groups[1].Value : "something";
                }
            }
            catch (IOException) { return "something"; }
        }

        private static bool Own(string address)
        {
            Uri asked;
            return Uri.TryCreate(address, UriKind.Absolute, out asked) && (asked.Scheme == "https" && string.Equals(asked.Host, Host, StringComparison.OrdinalIgnoreCase) || asked.Scheme == "about" || asked.Scheme == "data" || asked.Scheme == "blob");
        }

        // A message to the page, as JSON; false when it isn't JSON or the page isn't up yet.
        internal static bool Post(Control view, string json)
        {
            Microsoft.Web.WebView2.WinForms.WebView2 web = view as Microsoft.Web.WebView2.WinForms.WebView2;
            if (web == null || web.CoreWebView2 == null) return false;
            try { web.CoreWebView2.PostWebMessageAsJson(json); return true; }
            catch (ArgumentException) { return false; }
        }

        // A script's answer from the page, for the checks only.
        internal static System.Threading.Tasks.Task<string> Run(Control view, string script)
        {
            Microsoft.Web.WebView2.WinForms.WebView2 web = view as Microsoft.Web.WebView2.WinForms.WebView2;
            return web == null || web.CoreWebView2 == null ? null : web.ExecuteScriptAsync(script);
        }

        // Real input through DevTools, for the checks only: it lands where the page is hit on screen, as a mouse does.
        internal static System.Threading.Tasks.Task<string> Input(Control view, string method, string json)
        {
            Microsoft.Web.WebView2.WinForms.WebView2 web = view as Microsoft.Web.WebView2.WinForms.WebView2;
            return web == null || web.CoreWebView2 == null ? null : web.CoreWebView2.CallDevToolsProtocolMethodAsync(method, json);
        }

#if CHECKS
        // A page file opened as a double-click opens it, for the checks only: its own browser data in data, and the same
        // way out as a mod's page, so nothing it asks for reaches the network.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Control ShowFile(Control into, string file, string data, Action<string> failed)
        {
            Microsoft.Web.WebView2.WinForms.WebView2 view = new Microsoft.Web.WebView2.WinForms.WebView2 { Dock = DockStyle.Fill };
            into.Controls.Add(view);
            view.NavigationCompleted += delegate(object sender, Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs done)
            {
                if (!done.IsSuccess && failed != null) failed("the page didn't load (" + done.WebErrorStatus + ")");
            };
            StartFile(view, file, data, failed);
            return view;
        }

        private static async void StartFile(Microsoft.Web.WebView2.WinForms.WebView2 view, string file, string data, Action<string> failed)
        {
            try
            {
                Microsoft.Web.WebView2.Core.CoreWebView2EnvironmentOptions options = new Microsoft.Web.WebView2.Core.CoreWebView2EnvironmentOptions { AdditionalBrowserArguments = NoWayOut };
                Microsoft.Web.WebView2.Core.CoreWebView2Environment environment = await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(null, data, options);
                await view.EnsureCoreWebView2Async(environment);
                view.CoreWebView2.Settings.AreDevToolsEnabled = false;
                view.CoreWebView2.NewWindowRequested += delegate(object sender, Microsoft.Web.WebView2.Core.CoreWebView2NewWindowRequestedEventArgs asked) { asked.Handled = true; };
                // A test run tells the page so here too, as a string: a Uri would escape the ? of a file address.
                if (Displays.Test) view.CoreWebView2.Navigate(new Uri(file).AbsoluteUri + "?checks=1"); else view.Source = new Uri(file);
            }
            catch (Exception caughtOne)
            {
                if (failed != null) failed("WebView2 couldn't start: " + caughtOne.Message);
            }
        }
#endif
#else
        internal static Control Show(Control into, string id, string web, string data, string page, Action<string> heard, Action shown, Action<string> failed) { return null; }
        internal static bool Post(Control view, string json) { return false; }
        internal static System.Threading.Tasks.Task<string> Run(Control view, string script) { return null; }
        internal static System.Threading.Tasks.Task<string> Input(Control view, string method, string json) { return null; }
#if CHECKS
        internal static Control ShowFile(Control into, string file, string data, Action<string> failed) { return null; }
#endif
#endif
    }

    internal sealed partial class Mainframe
    {
        private readonly Dictionary<string, ModWebSheet> modWebs = new Dictionary<string, ModWebSheet>();

        internal void OpenModWeb(string id, string name, string web, string data, string page, Action<string> heard, Action closed)
        {
            ModWebSheet open;
            if (modWebs.TryGetValue(id, out open) && !open.IsDisposed)
            {
                if (open.WindowState == FormWindowState.Minimized) open.WindowState = FormWindowState.Normal;
                open.Show();
                if (!Displays.Test) open.Activate();
                return;
            }
            open = new ModWebSheet(this, SheetZoom(ModWebSheet.Wide, ModWebSheet.Tall), id, name, web, data, page, heard, closed);
            modWebs[id] = open;
            open.Show();
            if (!Displays.Test) open.Activate();
        }

        internal bool ModWebOpen(string id) { ModWebSheet open; return modWebs.TryGetValue(id, out open) && !open.IsDisposed; }

        internal void SendModWeb(string id, string json)
        {
            ModWebSheet open;
            if (modWebs.TryGetValue(id, out open) && !open.IsDisposed) open.Send(json);
        }

        internal void CloseModWeb(string id)
        {
            ModWebSheet open;
            if (modWebs.TryGetValue(id, out open) && !open.IsDisposed) open.Close();
            modWebs.Remove(id);
        }

        // For the checks: whether a mod's page is up, and a script's answer from it.
        internal bool ModWebShown(string id) { ModWebSheet open; return modWebs.TryGetValue(id, out open) && !open.IsDisposed && open.Shown; }

        internal System.Threading.Tasks.Task<string> ModWebRun(string id, string script)
        {
            ModWebSheet open;
            return modWebs.TryGetValue(id, out open) && !open.IsDisposed ? ModWeb.Run(open.View, script) : null;
        }

        internal System.Threading.Tasks.Task<string> ModWebInput(string id, string method, string json)
        {
            ModWebSheet open;
            return modWebs.TryGetValue(id, out open) && !open.IsDisposed ? ModWeb.Input(open.View, method, json) : null;
        }

        internal string ModWebTitle(string id) { ModWebSheet open; return modWebs.TryGetValue(id, out open) && !open.IsDisposed ? open.Text : null; }

        // A mod's page in a window laid out as the planner's: its name as the heading, minimise, size and close at the bar's
        // right end, the page filling the rest inside her frame, titled "DesktopNeon <name>".
        private sealed class ModWebSheet : ModSheet
        {
            // Tall enough that the page inside the rails keeps the 727 it had when it reached her edge.
            internal const int Wide = 1280, Tall = 797, Bar = 50;
            private readonly Key tuck, grow;
            private Key shut;
            private readonly Label line;
            private readonly System.Windows.Forms.Panel well;
            private readonly Action closed;
            private readonly List<string> waiting = new List<string>();
            internal Control View;
            internal volatile bool Shown;
            internal readonly string Id;

            internal ModWebSheet(Mainframe owner, float zoom, string id, string name, string web, string data, string page, Action<string> heard, Action closed)
                : base(owner, zoom, "DesktopNeon " + name, name.ToUpperInvariant(), Wide, Tall)
            {
                Id = id;
                this.closed = closed;
                ShowInTaskbar = true;
                MinimumSize = new Size(Z(720), Z(420));
                foreach (Control one in Controls) { Key key = one as Key; if (key != null && key.Glyph == 2) shut = key; }
                tuck = new Key { Glyph = 1, AccessibleName = "Minimize" };
                tuck.Click += delegate { WindowState = FormWindowState.Minimized; };
                grow = new Key { Glyph = 9, AccessibleName = "Maximize" };
                grow.Click += delegate { WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized; };
                Controls.Add(tuck);
                Controls.Add(grow);
                well = new System.Windows.Forms.Panel { BackColor = Ground };
                Controls.Add(well);
                line = new Note { Font = Font, ForeColor = Rose, BackColor = Ground, AutoSize = false, UseMnemonic = false, TextAlign = ContentAlignment.MiddleCenter, Visible = false };
                well.Controls.Add(line);
                if (PlannerSheet.NoRuntime || !PlannerWeb.Ready()) Say("WebView2 not found");
                else View = ModWeb.Show(well, id, web, data, page, heard, delegate { Shown = true; line.Visible = false; Flush(); }, delegate(string why) { Brain.Log("mod " + id, -1, "Its page didn't show: " + why + "."); Say("The page didn't load"); });
                Place();
                ResumeLayout(false);
            }

            internal string LineShown { get { return line.Visible ? line.Text : null; } }

            private void Say(string words)
            {
                line.Text = words;
                line.Visible = true;
            }

            // Messages sent before the page is up wait for it.
            internal void Send(string json)
            {
                if (!Shown) { if (waiting.Count < 500) waiting.Add(json); return; }
                if (!ModWeb.Post(View, json)) Brain.Log("mod " + Id, -1, "A message to its page wasn't JSON and wasn't sent.");
            }

            private void Flush()
            {
                string[] held = waiting.ToArray();
                waiting.Clear();
                foreach (string json in held) Send(json);
            }

            private void Place()
            {
                if (shut == null || well == null) return;
                int right = ClientSize.Width;
                shut.Left = right - Z(54);
                grow.Bounds = new Rectangle(right - Z(84), shut.Top, shut.Width, shut.Height);
                tuck.Bounds = new Rectangle(right - Z(114), shut.Top, shut.Width, shut.Height);
                // The page stays inside the frame's rails, as her plates and bands do, so none of it sits under her edge.
                int rim = Armour.On ? (int)Math.Ceiling(Armour.Inside * Zoom) : Z(3);
                well.Bounds = new Rectangle(rim, Z(Bar), ClientSize.Width - 2 * rim, ClientSize.Height - Z(Bar) - rim);
                line.Bounds = new Rectangle(0, 0, well.Width, Z(60));
            }

            // A test run shows it without taking the keyboard from what is in front.
            protected override bool ShowWithoutActivation { get { return Displays.Test; } }

            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                Location = Spot();
            }

            protected override Point Spot()
            {
                Rectangle area = WindowPlace.Area();
                Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
                return WindowPlace.Middle(Size, area);
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                Place();
            }

            protected override void OnFormClosed(FormClosedEventArgs e)
            {
                base.OnFormClosed(e);
                if (closed != null) closed();
            }

            protected override void WndProc(ref Message message)
            {
                base.WndProc(ref message);
                if (message.Msg != 0x0084 || WindowState == FormWindowState.Maximized) return;
                Point at = PointToClient(new Point((short)((long)message.LParam & 0xFFFF), (short)(((long)message.LParam >> 16) & 0xFFFF)));
                int edge = Z(6);
                bool left = at.X < edge, right = at.X >= ClientSize.Width - edge, top = at.Y < edge, bottom = at.Y >= ClientSize.Height - edge;
                if (top && left) message.Result = new IntPtr(13);
                else if (top && right) message.Result = new IntPtr(14);
                else if (bottom && left) message.Result = new IntPtr(16);
                else if (bottom && right) message.Result = new IntPtr(17);
                else if (left) message.Result = new IntPtr(10);
                else if (right) message.Result = new IntPtr(11);
                else if (top) message.Result = new IntPtr(12);
                else if (bottom) message.Result = new IntPtr(15);
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                // Esc belongs to the page here, not to closing the window.
                if (e.KeyCode == Keys.Escape) return;
                base.OnKeyDown(e);
            }
        }
    }
}
#endif

#if CHECKS && !CROSS
namespace DesktopNeon
{
    internal sealed partial class Companion
    {
        // A mod's page: refused without the web permission; with it, its title, messages both ways as JSON, every outside
        // address it tries refused and logged, and closed with the mod.
        private void SmokeModWeb(List<string> checks, string output)
        {
            Mods mods = ModList;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            mainframe.ModAsk = delegate(ModFile file, string hash) { return true; };
            Func<string, string, string, string> write = delegate(string id, string permissions, string body)
            {
                string file = Path.Combine(output, id + Mods.CodeExtension);
                File.WriteAllText(file, "// capri-mod: 1\n// id: " + id + "\n// name: " + id + "\n// version: 1\n// author: Smoke\n// description: A test.\n" + (permissions == null ? "" : "// permissions: " + permissions + "\n")
                    + "using System; using System.IO; using DesktopNeon;\n" + body);
                return file;
            };
            Func<Func<bool>, int, bool> until = delegate(Func<bool> done, int ms)
            {
                System.Diagnostics.Stopwatch waited = System.Diagnostics.Stopwatch.StartNew();
                while (!done() && waited.ElapsedMilliseconds < ms) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                return done();
            };
            try
            {
                // Her scan: a page mod whose code names a site gets the High row; one that names none, or only its own page, doesn't.
                string head = "// capri-mod: 1\n// id: scan\n// name: scan\n// version: 1\n// author: Smoke\n// description: A test.\n// permissions: web\nusing System; using DesktopNeon;\n";
                string tail = " public class M : INeonMod { public void Start(INeonHost h) { } public bool Heard(string w) { return false; } public void Stop() { } }";
                ModFile reaching = Mods.ReadCode(head + "class P { string s = \"<img src='https://example.org/a.png'>\"; }" + tail), own = Mods.ReadCode(head + "class P { string s = \"https://mod.local/index.html\"; }" + tail);
                if (Array.IndexOf(reaching.Reaches, Mods.PageReaches) < 0 || Array.IndexOf(own.Reaches, Mods.PageReaches) >= 0 || Array.IndexOf(own.Reaches, Mods.UntrustedSite) >= 0 || Mods.GroupOf(Mods.PageReaches) != 'H')
                    throw new Exception("Her scan didn't mark a page mod naming a site High: " + string.Join(", ", reaching.Reaches) + " / " + string.Join(", ", own.Reaches));
                mods.Clear();
                if (mainframe.ImportMod(write("webless", null, "public class M : INeonMod { public void Start(INeonHost h) { h.Web.Open(null, null, null); } public bool Heard(string w) { return false; } public void Stop() { } }"))
                    || mods.Running != 0 || mainframe.ModStatusText.IndexOf("didn't ask for the web permission", StringComparison.Ordinal) < 0)
                    throw new Exception("A mod without the web permission opened a page: " + mainframe.ModStatusText);
                mods.Clear();
                // Two versions of a page mod made with one fixed time on every entry and on the zip files, at one size: the
                // second is read once it is laid, and what is laid takes the time it was laid.
                DateTime fixedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), layStart = DateTime.UtcNow.AddSeconds(-2);
                Func<string, string> version = delegate(string said)
                {
                    string folder = Path.Combine(output, "laid-" + said);
                    Directory.CreateDirectory(folder);
                    foreach (string[] one in new[] { new[] { Mods.WebZip, "index.html", "page " + said, "data.json", "{\"v\":\"" + said + "\"}" }, new[] { Mods.ArtZip, "a.png", "art " + said, null, null } })
                    {
                        string zipped = Path.Combine(folder, one[0]);
                        using (System.IO.Compression.ZipArchive made = System.IO.Compression.ZipFile.Open(zipped, System.IO.Compression.ZipArchiveMode.Create))
                            for (int n = 1; n < one.Length && one[n] != null; n += 2)
                            {
                                System.IO.Compression.ZipArchiveEntry entry = made.CreateEntry(one[n], System.IO.Compression.CompressionLevel.NoCompression);
                                entry.LastWriteTime = new DateTimeOffset(fixedAt);
                                using (StreamWriter text = new StreamWriter(entry.Open())) text.Write(one[n + 1]);
                            }
                        File.SetLastWriteTimeUtc(zipped, fixedAt);
                    }
                    string code = Path.Combine(folder, "laidweb" + Mods.CodeExtension);
                    File.Copy(write("laidweb", "web", "public class M : INeonMod { public void Start(INeonHost h) { } public bool Heard(string w) { return false; } public void Stop() { } }"), code, true);
                    return code;
                };
                string first = version("one"), second = version("two");
                if (new FileInfo(Path.Combine(Path.GetDirectoryName(first), Mods.WebZip)).Length != new FileInfo(Path.Combine(Path.GetDirectoryName(second), Mods.WebZip)).Length)
                    throw new Exception("The two page zips aren't one size, so this case can't hold them alike.");
                List<string> stale = new List<string>();
                if (mods.Import(first, (f, h) => true) == null) throw new Exception("The first page version wasn't taken in.");
                string laidWeb = Path.Combine(mods.HomeOf("laidweb"), "laidweb-data", "web"), laidArt = Path.Combine(mods.HomeOf("laidweb"), "laidweb-data", "art", "a.png");
                byte[] readOne = ModWeb.Read(laidWeb, "index.html");
                if (readOne == null || System.Text.Encoding.UTF8.GetString(readOne) != "page one") stale.Add("the first version's page read " + (readOne == null ? "nothing" : System.Text.Encoding.UTF8.GetString(readOne)));
                if (mods.Import(second, (f, h) => true) == null) throw new Exception("The second page version wasn't taken in.");
                byte[] readTwo = ModWeb.Read(laidWeb, "index.html");
                if (readTwo == null || System.Text.Encoding.UTF8.GetString(readTwo) != "page two") stale.Add("after the second version, its page read " + (readTwo == null ? "nothing" : System.Text.Encoding.UTF8.GetString(readTwo)));
                string data = Path.Combine(laidWeb, "data.json");
                if (!File.Exists(data) || File.ReadAllText(data) != "{\"v\":\"two\"}") stale.Add("its laid data.json is " + (File.Exists(data) ? File.ReadAllText(data) : "missing"));
                foreach (string laidFile in new[] { ModWeb.ZipOf(laidWeb), data, laidArt })
                    if (!File.Exists(laidFile) || File.GetLastWriteTimeUtc(laidFile) < layStart) stale.Add(Path.GetFileName(laidFile) + " kept " + (File.Exists(laidFile) ? File.GetLastWriteTimeUtc(laidFile).ToString("u") : "nothing") + ", not the time it was laid");
                if (stale.Count > 0) throw new Exception("A page mod made with fixed times went stale: " + string.Join("; ", stale.ToArray()));
                checks.Add("PASS laid with fixed times: a second version of a page mod at the first's time and size is read as the new one; its web.zip, data and art take the time they were laid");
                mods.Clear();
                const string page = "<!doctype html><title>start</title><img src=\\\"https://example.org/a.png\\\"><script>"
                    + "chrome.webview.addEventListener('message',function(e){document.title=['got',JSON.stringify(e.data)].join(':');});"
                    + "chrome.webview.postMessage({hi:1});fetch('http://127.0.0.1:9/x').catch(function(){});</script>";
                string body = "public class M : INeonMod { INeonHost c;\n"
                    + "public void Start(INeonHost h) { c = h; string web = Path.Combine(h.Folder, \"web\"); Directory.CreateDirectory(web);\n"
                    + "File.WriteAllText(Path.Combine(web, \"index.html\"), \"" + page + "\");\n"
                    + "h.Web.Open(null, \"index.html\", json => { File.WriteAllText(Path.Combine(c.Folder, \"heard\"), json); c.Web.Send(\"{\\\"echo\\\":\" + json + \"}\"); }); }\n"
                    + "public bool Heard(string w) { return false; } public void Stop() { } }";
                lock (ModWeb.Refused) ModWeb.Refused.Clear();
                if (!mainframe.ImportMod(write("webpage", "web", body))) throw new Exception("A mod with the web permission was refused: " + mainframe.ModStatusText);
                if (!PlannerWeb.Ready()) { checks.Add("LIMIT a mod's page: no WebView2 here, so only its permission was checked"); return; }
                string heard = Path.Combine(mods.HomeOf("webpage"), "webpage-data", "heard");
                if (!until(() => mainframe.ModWebShown("webpage"), 20000)) { checks.Add("LIMIT a mod's page: WebView2 didn't show it in 20 s"); return; }
                List<string> wrong = new List<string>();
                if (mainframe.ModWebTitle("webpage") != "DesktopNeon webpage") wrong.Add("its window is titled " + mainframe.ModWebTitle("webpage"));
                if (!until(() => File.Exists(heard) && File.ReadAllText(heard) == "{\"hi\":1}", 10000)) wrong.Add("the page's message didn't reach the mod as JSON: " + (File.Exists(heard) ? File.ReadAllText(heard) : "nothing"));
                string title = null;
                until(() => { var asked = mainframe.ModWebRun("webpage", "document.title"); if (asked != null) { while (!asked.IsCompleted) Application.DoEvents(); title = asked.Result; } return title == "\"got:{\\\"echo\\\":{\\\"hi\\\":1}}\""; }, 10000);
                if (title != "\"got:{\\\"echo\\\":{\\\"hi\\\":1}}\"") wrong.Add("the mod's answer didn't reach the page: " + title);
                mainframe.ModWebRun("webpage", "location.href='https://example.com/away';");
                Func<string, bool> refused = delegate(string part) { lock (ModWeb.Refused) return ModWeb.Refused.Exists(one => one.StartsWith("webpage: ", StringComparison.Ordinal) && one.Contains(part)); };
                if (!until(() => refused("example.org") && refused("127.0.0.1:9") && refused("going to https://example.com/away"), 10000))
                    lock (ModWeb.Refused) wrong.Add("not every outside address was refused and logged: " + string.Join("; ", ModWeb.Refused.ToArray()));
                mods.Clear();
                until(() => !mainframe.ModWebOpen("webpage"), 3000);
                if (mainframe.ModWebOpen("webpage")) wrong.Add("its window stayed open after the mod was removed");
                if (wrong.Count > 0) throw new Exception("A mod's page went wrong: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS a mod's page: her scan marks a page mod naming a site High; refused without the web permission; with it, a window titled DesktopNeon webpage, the page's message reaching the mod as JSON and its answer reaching the page, a picture, a fetch and going elsewhere each refused and logged, and the window closed with the mod");
            }
            finally
            {
                mods.Clear();
                mainframe.ModAsk = askWas;
            }
        }
    }
}
#endif
