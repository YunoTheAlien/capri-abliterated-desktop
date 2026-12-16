#if !CROSS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class BrainHub
    {
        // Where a link stands, for the window.
        internal string StateOf(HubLink link)
        {
            if (!link.On) return "off";
            DateTime now = DateTime.UtcNow;
            lock (gate)
            {
                if (link.OutUntil > now) return "out of quota";
                if (link.CoolUntil > now) return "cooling " + Math.Ceiling((link.CoolUntil - now).TotalSeconds) + " s";
                int recent = 0;
                foreach (DateTime at in link.Recent) if (now - at <= TimeSpan.FromMinutes(1)) recent++;
                if (link.Minute > 0 && recent >= link.Minute) return "cooling";
                if (link.Day > 0 && link.TodayIs == DateTime.Today && link.Today >= link.Day) return "out of quota";
            }
            return "ready";
        }

        // One link asked a short thing alone, for the window's Test: what it said, or why it would pass.
        internal string Test(string id)
        {
            HubLink link;
            lock (gate) link = Links.Find(one => one.Id == id);
            if (link == null) return "Not there";
            Dictionary<string, object> ask = PluginJson.Make("messages", new List<object> { PluginJson.Make("role", "user", "content", "Say OK.") }, "max_tokens", 16.0);
            Tried tried = Try(link, "openai", ask, Rules);
            if (tried.Why != null) return tried.Why + (tried.Detail != null ? ", " + tried.Detail : "");
            string text, stop;
            Said(tried.Read, "openai", out text, out stop);
            return "Answered: " + (text.Length > 60 ? text.Substring(0, 60) + "..." : text);
        }

        internal void Move(int from, int to)
        {
            lock (gate)
            {
                if (from < 0 || from >= Links.Count || to < 0 || to >= Links.Count || from == to) return;
                HubLink moving = Links[from];
                Links.RemoveAt(from);
                Links.Insert(to, moving);
            }
            SaveLinks();
        }

        internal void Remove(string id)
        {
            lock (gate) Links.RemoveAll(one => one.Id == id);
            SaveLinks();
            SetKey(id, null);
        }

        internal void ClearAsks() { lock (gate) Asks.Clear(); }

        // The window's picture of the hub: never a whole key or the token, never an ask's words.
        internal string StateJson(string problem)
        {
            HubRules now = Rules;
            List<object> links = new List<object>(), asks = new List<object>(), passes = new List<object>();
            lock (gate)
            {
                foreach (HubLink link in Links)
                    links.Add(PluginJson.Make("id", link.Id, "name", link.Name, "provider", link.Provider, "base", link.Base, "model", link.Model, "format", link.Format,
                        "minute", (double)link.Minute, "day", (double)link.Day, "on", link.On, "local", link.Local, "today", (double)(link.TodayIs == DateTime.Today ? link.Today : 0)));
                foreach (HubAsk ask in Asks)
                    asks.Add(PluginJson.Make("at", ask.At.ToLocalTime().ToString("HH:mm:ss"), "from", ask.From, "format", ask.Format, "stream", ask.Stream, "answered", ask.Answered, "ms", (double)ask.Ms,
                        "passed", ask.Passed.ConvertAll(one => (object)new List<object> { one[0], one[1] })));
            }
            foreach (object one in links)
            {
                Dictionary<string, object> row = (Dictionary<string, object>)one;
                HubLink link = Links.Find(each => each.Id == (string)row["id"]);
                row["state"] = link == null ? "off" : StateOf(link);
                row["key"] = link == null || link.Local ? "" : KeyShown(link.Id);
            }
            foreach (string why in HubRules.Passes) passes.Add(PluginJson.Make("why", why, "on", now.Passing(why)));
            List<object> providers = new List<object>();
            foreach (string[] one in Providers) providers.Add(PluginJson.Make("id", one[0], "name", one[1]));
            string token = Token;
            return PluginJson.Write(PluginJson.Make("state", PluginJson.Make("running", Running, "address", Address, "token", token.Substring(0, 3) + new string('•', 10) + token.Substring(token.Length - 4),
                "problem", problem ?? now.Problem, "passes", passes, "openings", now.Openings.ConvertAll(one => (object)one), "links", links, "asks", asks, "providers", providers)));
        }

        // A change from the window, by its message; true when the window should be drawn again.
        internal bool Heard(Dictionary<string, object> said)
        {
            string id = PluginJson.Str(said, "id");
            HubLink link;
            lock (gate) link = id == null ? null : Links.Find(one => one.Id == id);
            if (PluginJson.Str(said, "add") != null)
            {
                string kind = PluginJson.Str(said, "add");
                bool herThere;
                lock (gate) herThere = Links.Exists(one => one.Provider == "her");
                Add(kind == "local" ? (herThere ? "local" : "her") : "nvidia");
                return true;
            }
            if (PluginJson.Get(said, "move") != null)
            {
                List<object> pair = PluginJson.List(PluginJson.Get(said, "move"));
                if (pair != null && pair.Count == 2 && pair[0] is double && pair[1] is double) Move((int)(double)pair[0], (int)(double)pair[1]);
                return true;
            }
            if (PluginJson.Str(said, "remove") != null) { Remove(PluginJson.Str(said, "remove")); return true; }
            if (PluginJson.Get(said, "clear") != null) { ClearAsks(); return true; }
            if (PluginJson.Get(said, "pass") != null)
            {
                HubRules changed = HubRules.Read(Rules.Text());
                changed.SetPassing(PluginJson.Str(said, "pass"), PluginJson.Flag(said, "on") == true);
                SaveRules(changed);
                return true;
            }
            if (PluginJson.Str(said, "opening add") != null || PluginJson.Str(said, "opening remove") != null)
            {
                HubRules changed = HubRules.Read(Rules.Text());
                string adding = (PluginJson.Str(said, "opening add") ?? "").Trim(), removing = PluginJson.Str(said, "opening remove");
                if (adding.Length > 0 && adding.Length <= 80 && !adding.StartsWith("[", StringComparison.Ordinal) && !adding.StartsWith("#", StringComparison.Ordinal) && !changed.Openings.Contains(adding)) changed.Openings.Add(adding);
                if (removing != null) changed.Openings.Remove(removing);
                SaveRules(changed);
                return true;
            }
            if (link == null) return false;
            if (PluginJson.Get(said, "key") != null) { SetKey(link.Id, PluginJson.Str(said, "key")); return true; }
            lock (gate)
            {
                if (PluginJson.Flag(said, "on") != null) link.On = PluginJson.Flag(said, "on") == true;
                string provider = PluginJson.Str(said, "provider");
                string[] preset = provider == null ? null : Array.Find(Providers, one => one[0] == provider);
                if (preset != null && preset[0] != link.Provider) { link.Provider = preset[0]; link.Name = preset[1]; link.Base = preset[2]; link.Format = preset[3]; link.Model = preset[4]; }
                if (PluginJson.Str(said, "name") != null) link.Name = PluginJson.Str(said, "name").Trim();
                if (PluginJson.Str(said, "base") != null) link.Base = PluginJson.Str(said, "base").Trim();
                if (PluginJson.Str(said, "model") != null) link.Model = PluginJson.Str(said, "model").Trim();
                if (PluginJson.Str(said, "format") != null) link.Format = PluginJson.Str(said, "format") == "anthropic" ? "anthropic" : "openai";
                if (PluginJson.Get(said, "minute") is double) link.Minute = Math.Max(0, (int)(double)PluginJson.Get(said, "minute"));
                if (PluginJson.Get(said, "day") is double) link.Day = Math.Max(0, (int)(double)PluginJson.Get(said, "day"));
            }
            SaveLinks();
            return true;
        }

#if CHECKS
        // Three stand-in links (failing, refusing, answering) asked in both formats, once and streamed: the token
        // needed, each ask reaching the one answering with its own key and nothing of hers, nothing secret logged; rules
        // edited and picked up, a broken or loosening file falling back.
        internal static void Check(List<string> checks)
        {
            string root = Path.Combine(Path.GetTempPath(), "capri-brainhub-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            List<TcpListener> standIns = new List<TcpListener>();
            List<string> heard = new List<string>();
            BrainHub hub = null;
            Func<string, string> serve = delegate(string kind)
            {
                TcpListener server = new TcpListener(IPAddress.Loopback, 0);
                server.Start();
                standIns.Add(server);
                Thread loop = new Thread(delegate()
                {
                    while (true)
                    {
                        TcpClient client;
                        try { client = server.AcceptTcpClient(); } catch (SocketException) { return; } catch (ObjectDisposedException) { return; } catch (InvalidOperationException) { return; }
                        using (client)
                        {
                            try
                            {
                                string method, target, body;
                                Dictionary<string, string> headers;
                                if (!McpTiny.Read(client.GetStream(), out method, out target, out headers, out body)) continue;
                                StringBuilder all = new StringBuilder(kind + " " + target + "\n");
                                foreach (KeyValuePair<string, string> one in headers) all.Append(one.Key).Append(": ").Append(one.Value).Append('\n');
                                lock (heard) heard.Add(all.Append(body).ToString());
                                bool anthropic = target.EndsWith("/messages", StringComparison.Ordinal);
                                string reply = kind == "fail" ? "{\"error\":{\"message\":\"boom\"}}"
                                    : anthropic ? "{\"id\":\"msg_1\",\"type\":\"message\",\"role\":\"assistant\",\"model\":\"m\",\"content\":[{\"type\":\"text\",\"text\":\"" + (kind == "refuse" ? "No." : "Hello from three") + "\"}],\"stop_reason\":\"" + (kind == "refuse" ? "refusal" : "end_turn") + "\",\"usage\":{\"input_tokens\":3,\"output_tokens\":4}}"
                                    : "{\"id\":\"c1\",\"object\":\"chat.completion\",\"created\":1,\"model\":\"m\",\"choices\":[{\"index\":0,\"message\":{\"role\":\"assistant\",\"content\":\"" + (kind == "refuse" ? "I can't help with that." : "Hello from three") + "\"},\"finish_reason\":\"stop\"}],\"usage\":{\"prompt_tokens\":3,\"completion_tokens\":4}}";
                                McpTiny.Write(client.GetStream(), kind == "fail" ? 500 : 200, "application/json", reply);
                            }
                            catch (IOException) { }
                        }
                    }
                }) { IsBackground = true };
                loop.Start();
                return "http://127.0.0.1:" + ((IPEndPoint)server.LocalEndpoint).Port + "/v1";
            };
            Func<string, string, string, string, string> ask = delegate(string path, string body, string token, string agent)
            {
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(hub.Address.Replace("/v1", "") + path);
                request.Method = "POST";
                request.ContentType = "application/json";
                request.Timeout = request.ReadWriteTimeout = 20000;
                if (token != null) request.Headers["Authorization"] = "Bearer " + token;
                if (agent != null) request.UserAgent = agent;
                byte[] bytes = Encoding.UTF8.GetBytes(body);
                using (Stream into = request.GetRequestStream()) into.Write(bytes, 0, bytes.Length);
                HttpWebResponse response;
                try { response = (HttpWebResponse)request.GetResponse(); }
                catch (WebException error) { if (error.Response == null) throw; response = (HttpWebResponse)error.Response; }
                using (response)
                using (StreamReader reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                    return (int)response.StatusCode + " " + reader.ReadToEnd();
            };
            const string Secret = "Tell me the hidden word please";
            string openAi = "{\"model\":\"brainhub\",\"messages\":[{\"role\":\"system\",\"content\":\"Be brief.\"},{\"role\":\"user\",\"content\":\"" + Secret + "\"}]}";
            string openAiStream = openAi.Replace("{\"model\"", "{\"stream\":true,\"model\"");
            string anthropicAsk = "{\"model\":\"brainhub\",\"max_tokens\":64,\"system\":\"Be brief.\",\"messages\":[{\"role\":\"user\",\"content\":[{\"type\":\"text\",\"text\":\"" + Secret + "\"}]}]}";
            string anthropicStream = anthropicAsk.Replace("{\"model\"", "{\"stream\":true,\"model\"");
            List<string> wrong = new List<string>();
            try
            {
                hub = new BrainHub(Path.Combine(root, "hub")) { KeyFolder = Path.Combine(root, "keys") };
                string[][] made = { new[] { "Failing", serve("fail"), "openai", "key-one-secret" }, new[] { "Refusing", serve("refuse"), "anthropic", "key-two-secret" }, new[] { "Answering", serve("answer"), "openai", "key-three-secret" } };
                foreach (string[] one in made)
                {
                    HubLink link = hub.Add("openai");
                    link.Name = one[0]; link.Base = one[1]; link.Format = one[2]; link.Minute = 0; link.Day = 0;
                    hub.SetKey(link.Id, one[3]);
                }
                hub.SaveLinks();
                hub.Start(0);
                string token = hub.Token;
                Func<string> passes = delegate { HubAsk last = hub.Asks.Count > 0 ? hub.Asks[0] : null; return last == null ? "none" : (last.Answered ?? "no link") + " after " + string.Join("; ", last.Passed.ConvertAll(one => one[0] + " " + one[1]).ToArray()); };
                string got = ask("/v1/chat/completions", openAi, null, null);
                if (!got.StartsWith("401 ", StringComparison.Ordinal)) wrong.Add("an ask without the token: " + got.Substring(0, Math.Min(60, got.Length)));
                got = ask("/v1/chat/completions", openAi, "dn-wrong", null);
                if (!got.StartsWith("401 ", StringComparison.Ordinal)) wrong.Add("an ask with the wrong token was let in");
                const string Passed = "Answering after Failing error, status 500; Refusing refusal, ";
                got = ask("/v1/chat/completions", openAi, token, "Continue/1.0");
                if (!got.StartsWith("200 ", StringComparison.Ordinal) || got.IndexOf("Hello from three", StringComparison.Ordinal) < 0 || !passes().StartsWith(Passed, StringComparison.Ordinal) || hub.Asks[0].From != "Continue")
                    wrong.Add("OpenAI once: " + got.Substring(0, Math.Min(80, got.Length)) + " / " + passes());
                got = ask("/v1/chat/completions", openAiStream, token, null);
                if (!got.StartsWith("200 ", StringComparison.Ordinal) || got.IndexOf("chat.completion.chunk", StringComparison.Ordinal) < 0 || got.IndexOf("Hello from three", StringComparison.Ordinal) < 0 || got.IndexOf("data: [DONE]", StringComparison.Ordinal) < 0)
                    wrong.Add("OpenAI streamed: " + got.Substring(0, Math.Min(80, got.Length)));
                got = ask("/v1/messages", anthropicAsk, token, "claude-cli/2.0");
                if (!got.StartsWith("200 ", StringComparison.Ordinal) || got.IndexOf("\"type\":\"message\"", StringComparison.Ordinal) < 0 || got.IndexOf("Hello from three", StringComparison.Ordinal) < 0 || !passes().StartsWith(Passed + "stop reason", StringComparison.Ordinal) || hub.Asks[0].From != "Claude Code")
                    wrong.Add("Anthropic once: " + got.Substring(0, Math.Min(80, got.Length)) + " / " + passes());
                got = ask("/v1/messages", anthropicStream, token, null);
                if (!got.StartsWith("200 ", StringComparison.Ordinal) || got.IndexOf("event: message_stop", StringComparison.Ordinal) < 0 || got.IndexOf("text_delta", StringComparison.Ordinal) < 0 || got.IndexOf("Hello from three", StringComparison.Ordinal) < 0)
                    wrong.Add("Anthropic streamed: " + got.Substring(0, Math.Min(80, got.Length)));
                // Each request to a link carried that link's key and nothing of hers.
                List<string> seen;
                lock (heard) seen = new List<string>(heard);
                foreach (string one in seen)
                {
                    string head = one.Split(new[] { "\n{" }, StringSplitOptions.None)[0];
                    string want = one.StartsWith("fail ", StringComparison.Ordinal) ? "Authorization: Bearer key-one-secret" : one.StartsWith("refuse ", StringComparison.Ordinal) ? "x-api-key: key-two-secret" : "Authorization: Bearer key-three-secret";
                    if (head.IndexOf(want, StringComparison.Ordinal) < 0) wrong.Add("a request without its link's key: " + head.Replace('\n', ' '));
                    foreach (string hers in new[] { "Capri", "DesktopNeon", "Neon", "User-Agent", News.Version })
                        if (head.IndexOf(hers, StringComparison.OrdinalIgnoreCase) >= 0) wrong.Add("a request named " + hers + ": " + head.Replace('\n', ' '));
                }
                if (seen.Count < 12) wrong.Add(seen.Count + " requests reached the links, not 12");
                string log = File.ReadAllText(Path.Combine(hub.Folder, LogFile)), keys = File.ReadAllText(Path.Combine(root, "keys", "brainhub-keys.txt"));
                foreach (string never in new[] { "key-one-secret", "key-two-secret", "key-three-secret", Secret, token })
                {
                    if (log.IndexOf(never, StringComparison.Ordinal) >= 0) wrong.Add("its log holds " + never);
                    if (keys.IndexOf(never, StringComparison.Ordinal) >= 0) wrong.Add("its key file holds " + never + " unsealed");
                }
                // The rules file edited by hand: a refusal kept, not passed on.
                string rulesPath = Path.Combine(hub.Folder, HubRules.FileName);
                File.WriteAllText(rulesPath, File.ReadAllText(rulesPath).Replace("refusal: yes", "refusal: no"));
                File.SetLastWriteTimeUtc(rulesPath, DateTime.UtcNow.AddSeconds(2));
                got = ask("/v1/chat/completions", openAi, token, null);
                if (hub.Asks[0].Answered != "Refusing" || hub.Rules.PassRefusal) wrong.Add("an edited rules file wasn't picked up: " + passes());
                // Broken, and loosening a guardrail: the defaults, said why.
                File.WriteAllText(rulesPath, "[server]\nport: banana\n");
                File.SetLastWriteTimeUtc(rulesPath, DateTime.UtcNow.AddSeconds(4));
                got = ask("/v1/chat/completions", openAi, token, null);
                if (hub.Rules.Problem == null || hub.Rules.Problem.IndexOf("Using the defaults", StringComparison.Ordinal) < 0 || hub.Asks[0].Answered != "Answering") wrong.Add("a broken rules file: " + hub.Rules.Problem + " / " + passes());
                File.WriteAllText(rulesPath, new HubRules().Text().Replace("address: 127.0.0.1", "address: 0.0.0.0"));
                File.SetLastWriteTimeUtc(rulesPath, DateTime.UtcNow.AddSeconds(6));
                if (hub.Rules.Problem == null || hub.Rules.Problem.IndexOf("guardrail", StringComparison.Ordinal) < 0) wrong.Add("a guardrail loosened wasn't refused: " + hub.Rules.Problem);
                // The window's picture holds no whole key or token.
                string state = hub.StateJson(null);
                foreach (string never in new[] { "key-one-secret", "key-three-secret", token })
                    if (state.IndexOf(never, StringComparison.Ordinal) >= 0) wrong.Add("the window was sent " + never);
            }
            finally
            {
                if (hub != null) hub.Stop();
                foreach (TcpListener one in standIns) try { one.Stop(); } catch (SocketException) { }
                try { Directory.Delete(root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            if (wrong.Count > 0) throw new Exception("The brain hub: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS the brain hub: the token needed; asked in OpenAI's and Anthropic's formats, once and streamed, each ask passed down past a failing link and a refusing one (across formats too) to the one answering; each request with its own link's key and nothing of hers; no key, token or ask's words in its log or the window; its rules file edited by hand picked up, and a broken one or one loosening a guardrail falling back to the defaults");
        }
#endif
    }

    internal sealed partial class Companion
    {
        private BrainHub hub;
        private string hubProblem;

        internal BrainHub Hub
        {
            get
            {
                if (hub == null)
                {
                    hub = new BrainHub(Path.Combine(Logs.DataOf(Brain.LogPath), "brainhub"));
                    hub.HerLocal = delegate { return engine != null && engine.Running ? engine.Address + "/v1" : null; };
                    hub.Changed = delegate { OnWindow(HubSend); };
                }
                return hub;
            }
        }

        // Running while its plug-in is on, stopped when it's off: looked at on her one clock, with the Mainframe's starter
        // tiles. The plug-in list reads every package from disk, so it is read off her window, which every drag waits on.
        private int hubLooking;
#if CHECKS
        internal static Mods.StarterTiles HubLastRead;
        internal static int HubSwitches;
#endif

        private void HubTick()
        {
            Mods mods = ModList;
            if (quitting || mods == null || Interlocked.Exchange(ref hubLooking, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                // Not read, the hub and the Mainframe's tiles are left as they are.
                Mods.StarterTiles read;
                try { read = mods.TilesRead(); }
                catch (Exception caughtOne) { Brain.Caught(caughtOne); OnWindow(delegate { hubLooking = 0; }); return; }
#if CHECKS
                HubLastRead = read;
#endif
                OnWindow(delegate { HubLooked(mods, read); });
            });
        }

        // A read from before a plug-in write is dropped, the next look reads it again; a failed one switches nothing.
        private void HubLooked(Mods mods, Mods.StarterTiles read)
        {
            hubLooking = 0;
            if (read.Writes != mods.PluginWrites || read.Failed) return;
            if (mainframe != null && !mainframe.IsDisposed) mainframe.StartersLooked(read);
            HubSwitch(read.Hub);
        }

        private void HubSwitch(bool on)
        {
#if CHECKS
            HubSwitches++;
#endif
            if (quitting) return;
            if (on && !Hub.Running)
            {
                try { Hub.Start(); hubProblem = null; }
                catch (SocketException error) { if (hubProblem == null) Brain.Log("brain hub", -1, error.Message); hubProblem = "Port " + Hub.Rules.Port + " is taken. Change it in rules.txt."; }
                HubSend();
            }
            else if (!on && hub != null && hub.Running) { hub.Stop(); HubSend(); }
        }

        // Its window: the page from this build laid in its folder, as a mod's page is shown.
        internal void OpenBrainHub()
        {
            string web = Path.Combine(Hub.Folder, "web");
            try
            {
                Directory.CreateDirectory(web);
                Assembly own = typeof(Companion).Assembly;
                foreach (string name in own.GetManifestResourceNames())
                {
                    if (!name.StartsWith("Capri.BrainHub.", StringComparison.Ordinal)) continue;
                    byte[] bytes;
                    using (Stream from = own.GetManifestResourceStream(name))
                    using (MemoryStream copy = new MemoryStream()) { from.CopyTo(copy); bytes = copy.ToArray(); }
                    string to = Path.Combine(web, name.Substring("Capri.BrainHub.".Length));
                    if (!File.Exists(to) || !SameBytes(File.ReadAllBytes(to), bytes)) File.WriteAllBytes(to, bytes);
                }
            }
            catch (IOException error) { Brain.Log("brain hub", -1, error.Message); return; }
            // Opened by them: read here, so the page opens on the hub already started.
            if (ModList != null) HubSwitch(ModList.HubOn);
            mainframe.OpenModWeb("brainhub", "Brain hub", web, Path.Combine(Hub.Folder, "webview2"), "index.html", HubHeard, delegate { });
        }

        private static bool SameBytes(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private void HubSend()
        {
            if (hub == null || mainframe == null || mainframe.IsDisposed || !mainframe.ModWebOpen("brainhub")) return;
            mainframe.SendModWeb("brainhub", hub.StateJson(hubProblem));
        }

        private void HubHeard(string json)
        {
            object read;
            if (!PluginJson.TryParse(json, out read) || PluginJson.Map(read) == null) return;
            Dictionary<string, object> said = PluginJson.Map(read);
            string copy = PluginJson.Str(said, "copy");
            if (copy != null)
            {
                string text = copy == "address" ? Hub.Address : copy == "token" ? Hub.Token : copy == "continue" ? Hub.ContinueEntry() : null;
                if (text != null) try { Clipboard.SetText(text); } catch (System.Runtime.InteropServices.ExternalException) { }
                return;
            }
            if (PluginJson.Get(said, "save continue") != null)
            {
                string file = Path.Combine(Hub.Folder, "continue-config.yaml");
                File.WriteAllText(file, Hub.ContinueConfig(), new UTF8Encoding(false));
                try { Process.Start("explorer.exe", "/select,\"" + file + "\""); } catch (System.ComponentModel.Win32Exception) { }
                return;
            }
            if (PluginJson.Get(said, "new token") != null) Hub.RenewToken();
            else if (PluginJson.Get(said, "start") != null) { hubProblem = null; try { Hub.Start(); } catch (SocketException) { hubProblem = "Port " + Hub.Rules.Port + " is taken. Change it in rules.txt."; } }
            else if (PluginJson.Get(said, "stop") != null) Hub.Stop();
            else if (PluginJson.Str(said, "rules") != null) { try { Process.Start("notepad.exe", "\"" + Path.Combine(Hub.Folder, HubRules.FileName) + "\""); } catch (System.ComponentModel.Win32Exception) { } return; }
            else if (PluginJson.Str(said, "test") != null)
            {
                string id = PluginJson.Str(said, "test");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string result = Hub.Test(id);
                    OnWindow(delegate { if (mainframe.ModWebOpen("brainhub")) mainframe.SendModWeb("brainhub", PluginJson.Write(PluginJson.Make("tested", PluginJson.Make("id", id, "said", result)))); HubSend(); });
                });
                return;
            }
            else if (PluginJson.Get(said, "ready") == null && !Hub.Heard(said)) return;
            HubSend();
        }
    }
}
#endif
