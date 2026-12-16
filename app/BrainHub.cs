#if !CROSS
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace CapriDesktop
{
    // The brain hub's rules: one file, written with the defaults first, read again when saved, the same settings as its
    // window. Its guardrails can be read but not loosened: a file loosening one, or a line that can't be read, is
    // reported in the window and the defaults are used.
    internal sealed class HubRules
    {
        internal const string FileName = "rules.txt";
        internal bool PassError = true, PassNoConnection = true, PassQuota = true, PassTooLong = true, PassRefusal = true;
        internal List<string> Openings = new List<string> { "I can't help with", "I cannot help with", "I can't assist with", "I cannot assist with", "I'm unable to", "I am unable to", "I won't be able to", "Sorry, but I can't" };
        internal int Minute = 20, Day = 0, Port = 20130, Wait = 120;
        // Why the file wasn't used, or null.
        internal string Problem;

        internal static readonly string[] Passes = { "error", "no connection", "quota or tokens out", "too long", "refusal" };

        internal bool Passing(string why)
        {
            switch (why)
            {
                case "error": return PassError;
                case "no connection": return PassNoConnection;
                case "quota or tokens out": return PassQuota;
                case "too long": return PassTooLong;
                case "refusal": return PassRefusal;
            }
            return true;
        }

        internal void SetPassing(string why, bool on)
        {
            switch (why)
            {
                case "error": PassError = on; break;
                case "no connection": PassNoConnection = on; break;
                case "quota or tokens out": PassQuota = on; break;
                case "too long": PassTooLong = on; break;
                case "refusal": PassRefusal = on; break;
            }
        }

        internal string Text()
        {
            StringBuilder text = new StringBuilder();
            text.Append("# Brain hub rules. Edit and save: the hub reads them again. A line it can't read, or a guardrail loosened,\n");
            text.Append("# puts the defaults back and its window says why.\n\n");
            text.Append("[passes on]\n");
            foreach (string why in Passes) text.Append(why).Append(": ").Append(Passing(why) ? "yes" : "no").Append('\n');
            text.Append("\n[refusal openings]\n");
            foreach (string one in Openings) text.Append(one).Append('\n');
            text.Append("\n[new link]\na minute: ").Append(Minute).Append("\na day: ").Append(Day).Append('\n');
            text.Append("\n[server]\nport: ").Append(Port).Append("\nwait seconds: ").Append(Wait).Append('\n');
            text.Append("\n[guardrails]\naddress: 127.0.0.1\ntoken needed: yes\nanonymous requests: yes\nkeys and asks in the log: no\n");
            return text.ToString();
        }

        internal static HubRules Read(string text)
        {
            HubRules read = new HubRules { Openings = new List<string>() };
            string section = null;
            int number = 0;
            foreach (string raw in (text ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                number++;
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                if (line.StartsWith("[", StringComparison.Ordinal) && line.EndsWith("]", StringComparison.Ordinal)) { section = line.Substring(1, line.Length - 2).Trim().ToLowerInvariant(); continue; }
                if (section == "refusal openings") { read.Openings.Add(line); continue; }
                int colon = line.IndexOf(':');
                if (colon <= 0 || section == null) return Broken("line " + number + " isn't a setting: " + Cut(line));
                string key = line.Substring(0, colon).Trim().ToLowerInvariant(), value = line.Substring(colon + 1).Trim().ToLowerInvariant();
                bool yes = value == "yes", no = value == "no";
                int whole;
                bool isNumber = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out whole);
                if (section == "passes on")
                {
                    if (Array.IndexOf(Passes, key) < 0 || !(yes || no)) return Broken("line " + number + ": " + Cut(line));
                    read.SetPassing(key, yes);
                }
                else if (section == "new link" && key == "a minute" && isNumber) read.Minute = whole;
                else if (section == "new link" && key == "a day" && isNumber) read.Day = whole;
                else if (section == "server" && key == "port" && isNumber && whole >= 1024 && whole <= 65535) read.Port = whole;
                else if (section == "server" && key == "wait seconds" && isNumber && whole >= 5 && whole <= 900) read.Wait = whole;
                else if (section == "guardrails")
                {
                    bool kept = key == "address" ? value == "127.0.0.1" || value == "localhost"
                        : key == "token needed" || key == "anonymous requests" ? yes
                        : key == "keys and asks in the log" ? no : false;
                    if (!kept) return Broken("line " + number + " loosens a guardrail: " + Cut(line));
                }
                else return Broken("line " + number + ": " + Cut(line));
            }
            return read;
        }

        private static HubRules Broken(string why) { return new HubRules { Problem = "rules.txt " + why + ". Using the defaults." }; }

        private static string Cut(string line) { return line.Length > 60 ? line.Substring(0, 57) + "..." : line; }
    }

    // One link in the chain: a key and model at a provider, or a server on this PC.
    internal sealed class HubLink
    {
        internal string Id, Name, Provider, Base, Model, Format = "openai";
        internal int Minute, Day;
        internal bool On = true;
        // Not kept: its asks this minute and today, and how long it rests.
        internal readonly Queue<DateTime> Recent = new Queue<DateTime>();
        internal int Today;
        internal DateTime TodayIs = DateTime.Today, CoolUntil, OutUntil;

        internal bool Local { get { return Provider == "her" || Provider == "local"; } }
    }

    // A row of the hub's log: who asked, who answered and why each before passed. Never a key or the ask's words.
    internal sealed class HubAsk
    {
        internal DateTime At;
        internal string From, Format, Answered;
        internal bool Stream;
        internal long Ms;
        internal readonly List<string[]> Passed = new List<string[]>();
    }

    // The brain hub: one address on 127.0.0.1 with a token, in OpenAI's and Anthropic's formats. An ask goes to the
    // first link on and down the chain as its rules say, each answer read whole so a refusal can pass. Across formats
    // only its words go on.
    internal sealed partial class BrainHub
    {
        internal const string LinksFile = "links.txt", LogFile = "asks.txt";
        internal readonly string Folder;
        private readonly object gate = new object();
        private TcpListener listener;
        private Thread accepting;
        private HubRules rules;
        private DateTime rulesAt;
        internal readonly List<HubLink> Links = new List<HubLink>();
        internal readonly List<HubAsk> Asks = new List<HubAsk>();
        // Her own engine's address while it runs, for the "her" link; set by her.
        internal Func<string> HerLocal = delegate { return null; };
        // Told on her side when an ask finishes or the rules change, to redraw the window.
        internal Action Changed;
        // Where keys and the token are kept, sealed for this Windows user; the check sets its own.
        internal string KeyFolder;
        internal int PortInUse;

        internal static readonly string[][] Providers =
        {
            new[] { "nvidia", "NVIDIA", "https://integrate.api.nvidia.com/v1", "openai", "meta/llama-3.3-70b-instruct" },
            new[] { "gemini", "Google Gemini", "https://generativelanguage.googleapis.com/v1beta/openai", "openai", "gemini-2.5-flash" },
            new[] { "openrouter", "OpenRouter", "https://openrouter.ai/api/v1", "openai", "deepseek/deepseek-chat-v3-0324:free" },
            new[] { "openai", "OpenAI", "https://api.openai.com/v1", "openai", "gpt-4o-mini" },
            new[] { "anthropic", "Anthropic", "https://api.anthropic.com/v1", "anthropic", "claude-sonnet-4-5" },
            new[] { "her", "Her local brain", "", "openai", "local" },
            new[] { "local", "Local server", "http://127.0.0.1:1234/v1", "openai", "local" },
        };

        internal BrainHub(string folder) { Folder = folder; Directory.CreateDirectory(folder); LoadLinks(); }

        // The rules as the file has them now, read again whenever it changed; written with the defaults when missing.
        internal HubRules Rules
        {
            get
            {
                string path = Path.Combine(Folder, HubRules.FileName);
                lock (gate)
                {
                    try
                    {
                        if (!File.Exists(path)) File.WriteAllText(path, new HubRules().Text(), new UTF8Encoding(false));
                        DateTime at = File.GetLastWriteTimeUtc(path);
                        if (rules == null || at != rulesAt) { rules = HubRules.Read(File.ReadAllText(path)); rulesAt = at; }
                    }
                    catch (IOException error) { rules = new HubRules { Problem = "rules.txt couldn't be read: " + error.Message + ". Using the defaults." }; }
                    catch (UnauthorizedAccessException error) { rules = new HubRules { Problem = "rules.txt couldn't be read: " + error.Message + ". Using the defaults." }; }
                    return rules;
                }
            }
        }

        // The window's change to the rules, written to the file: the two are the same settings.
        internal void SaveRules(HubRules changed)
        {
            string path = Path.Combine(Folder, HubRules.FileName);
            lock (gate)
            {
                File.WriteAllText(path, changed.Text(), new UTF8Encoding(false));
                rules = null;
            }
        }

        // ---- Links, keys and the token ----

        private void LoadLinks()
        {
            string path = Path.Combine(Folder, LinksFile);
            if (!File.Exists(path)) return;
            foreach (string line in File.ReadAllLines(path))
            {
                string[] parts = line.Split('\t');
                if (parts.Length < 9) continue;
                int minute, day;
                int.TryParse(parts[7], out minute);
                int.TryParse(parts[8], out day);
                Links.Add(new HubLink { Id = parts[0], On = parts[1] == "on", Name = parts[2], Provider = parts[3], Base = parts[4], Model = parts[5], Format = parts[6] == "anthropic" ? "anthropic" : "openai", Minute = minute, Day = day });
            }
        }

        internal void SaveLinks()
        {
            StringBuilder text = new StringBuilder();
            lock (gate)
                foreach (HubLink link in Links)
                    text.Append(link.Id).Append('\t').Append(link.On ? "on" : "off").Append('\t').Append(Clean(link.Name)).Append('\t').Append(link.Provider).Append('\t')
                        .Append(Clean(link.Base)).Append('\t').Append(Clean(link.Model)).Append('\t').Append(link.Format).Append('\t').Append(link.Minute).Append('\t').Append(link.Day).Append('\n');
            File.WriteAllText(Path.Combine(Folder, LinksFile), text.ToString(), new UTF8Encoding(false));
        }

        private static string Clean(string text) { return (text ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ').Trim(); }

        internal HubLink Add(string provider)
        {
            string[] preset = Array.Find(Providers, one => one[0] == provider) ?? Providers[0];
            HubRules now = Rules;
            HubLink link = new HubLink
            {
                Id = Guid.NewGuid().ToString("N").Substring(0, 10), Provider = preset[0], Name = preset[1], Base = preset[2], Format = preset[3], Model = preset[4],
                Minute = preset[0] == "her" || preset[0] == "local" ? 0 : now.Minute, Day = preset[0] == "her" || preset[0] == "local" ? 0 : now.Day
            };
            lock (gate) Links.Add(link);
            SaveLinks();
            return link;
        }

        private string KeyPath { get { return Path.Combine(KeyFolder ?? McpSignIn.Home, "brainhub-keys.txt"); } }

        private Dictionary<string, string> SealedKeys()
        {
            Dictionary<string, string> keys = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                if (File.Exists(KeyPath))
                    foreach (string line in File.ReadAllLines(KeyPath))
                    {
                        int tab = line.IndexOf('\t');
                        if (tab > 0) keys[line.Substring(0, tab)] = line.Substring(tab + 1);
                    }
            }
            catch (IOException) { }
            return keys;
        }

        private void WriteKeys(Dictionary<string, string> keys)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(KeyPath));
            if (KeyFolder == null) McpSignIn.Gate(Path.GetDirectoryName(KeyPath));
            StringBuilder text = new StringBuilder();
            foreach (KeyValuePair<string, string> one in keys) text.Append(one.Key).Append('\t').Append(one.Value).Append('\n');
            File.WriteAllText(KeyPath, text.ToString(), new UTF8Encoding(false));
        }

        // A link's key, sealed for this Windows user, apart from her brain's keys; an empty one takes it away.
        internal void SetKey(string id, string key)
        {
            lock (gate)
            {
                Dictionary<string, string> keys = SealedKeys();
                if (string.IsNullOrWhiteSpace(key)) keys.Remove(id); else keys[id] = Voice.Protect(key.Trim());
                WriteKeys(keys);
            }
        }

        private string KeyOf(string id)
        {
            string sealedKey;
            lock (gate) if (!SealedKeys().TryGetValue(id, out sealedKey)) return null;
            try { return Voice.Unprotect(sealedKey); } catch (CryptographicException) { return null; }
        }

        // The key's ends, for the window: never the whole of it.
        internal string KeyShown(string id)
        {
            string key = KeyOf(id);
            if (string.IsNullOrEmpty(key)) return "";
            return key.Length <= 10 ? new string('•', 8) : key.Substring(0, 4) + new string('•', 8) + key.Substring(key.Length - 3);
        }

        // The token an app gives to be let in, made once and kept sealed; New makes another.
        internal string Token
        {
            get
            {
                lock (gate)
                {
                    Dictionary<string, string> keys = SealedKeys();
                    string sealedToken, token = null;
                    if (keys.TryGetValue("token", out sealedToken)) try { token = Voice.Unprotect(sealedToken); } catch (CryptographicException) { }
                    if (string.IsNullOrEmpty(token)) { token = NewToken(); keys["token"] = Voice.Protect(token); WriteKeys(keys); }
                    return token;
                }
            }
        }

        internal void RenewToken()
        {
            lock (gate)
            {
                Dictionary<string, string> keys = SealedKeys();
                keys["token"] = Voice.Protect(NewToken());
                WriteKeys(keys);
            }
        }

        private static string NewToken()
        {
            byte[] bytes = new byte[24];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            return "dn-" + BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }

        internal string Address { get { return "http://127.0.0.1:" + (PortInUse > 0 ? PortInUse : Rules.Port) + "/v1"; } }

        // ---- The server ----

        internal bool Running { get { lock (gate) return listener != null; } }

        internal void Start(int port = -1)
        {
            lock (gate)
            {
                if (listener != null) return;
                TcpListener made = new TcpListener(IPAddress.Loopback, port >= 0 ? port : Rules.Port);
                made.Start();
                listener = made;
                PortInUse = ((IPEndPoint)made.LocalEndpoint).Port;
                accepting = new Thread(delegate() { Accept(made); }) { IsBackground = true, Name = "Brain hub" };
                accepting.Start();
            }
            Brain.Log("brain hub", -1, "Listening on " + Address);
        }

        internal void Stop()
        {
            TcpListener was;
            lock (gate) { was = listener; listener = null; PortInUse = 0; }
            if (was == null) return;
            try { was.Stop(); } catch (SocketException) { }
            Brain.Log("brain hub", -1, "Stopped");
        }

        private void Accept(TcpListener from)
        {
            while (true)
            {
                TcpClient client;
                try { client = from.AcceptTcpClient(); }
                catch (SocketException) { return; }
                catch (ObjectDisposedException) { return; }
                catch (InvalidOperationException) { return; }
                ThreadPool.QueueUserWorkItem(delegate { Serve(client); });
            }
        }

        private const int LargestAsk = 16 * 1024 * 1024;

        private static bool ReadAsk(Stream from, out string method, out string target, out Dictionary<string, string> headers, out string body)
        {
            method = target = null;
            body = "";
            headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            List<byte> head = new List<byte>();
            byte[] one = new byte[1];
            while (head.Count < 32768)
            {
                if (from.Read(one, 0, 1) != 1) return false;
                head.Add(one[0]);
                int n = head.Count;
                if (n >= 4 && head[n - 4] == 13 && head[n - 3] == 10 && head[n - 2] == 13 && head[n - 1] == 10) break;
            }
            string[] lines = Encoding.ASCII.GetString(head.ToArray()).Split(new[] { "\r\n" }, StringSplitOptions.None);
            string[] first = lines[0].Split(' ');
            if (first.Length < 2) return false;
            method = first[0];
            target = first[1];
            foreach (string line in lines)
            {
                int colon = line.IndexOf(':');
                if (colon > 0) headers[line.Substring(0, colon).Trim()] = line.Substring(colon + 1).Trim();
            }
            string length;
            int size;
            if (headers.TryGetValue("Content-Length", out length) && int.TryParse(length, out size) && size > 0)
            {
                if (size > LargestAsk) return false;
                byte[] bytes = new byte[size];
                int got = 0;
                while (got < size)
                {
                    int more = from.Read(bytes, got, size - got);
                    if (more <= 0) return false;
                    got += more;
                }
                body = Encoding.UTF8.GetString(bytes);
            }
            return true;
        }

        private static void Send(Stream to, int status, string body, string type = "application/json")
        {
            byte[] bytes = new UTF8Encoding(false).GetBytes(body ?? "");
            string head = "HTTP/1.1 " + status + " " + (status == 200 ? "OK" : status == 401 ? "Unauthorized" : status == 404 ? "Not Found" : "Error") + "\r\nContent-Type: " + type
                + "\r\nContent-Length: " + bytes.Length + "\r\nConnection: close\r\n\r\n";
            byte[] top = Encoding.ASCII.GetBytes(head);
            to.Write(top, 0, top.Length);
            to.Write(bytes, 0, bytes.Length);
            to.Flush();
        }

        private static void SendStream(Stream to, string events)
        {
            byte[] top = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nCache-Control: no-cache\r\nConnection: close\r\n\r\n");
            to.Write(top, 0, top.Length);
            byte[] bytes = new UTF8Encoding(false).GetBytes(events);
            to.Write(bytes, 0, bytes.Length);
            to.Flush();
        }

        private static bool Same(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        private void Serve(TcpClient client)
        {
            using (client)
            {
                try
                {
                    client.ReceiveTimeout = 30000;
                    Stream stream = client.GetStream();
                    string method, target, body;
                    Dictionary<string, string> headers;
                    if (!ReadAsk(stream, out method, out target, out headers, out body)) { Send(stream, 400, Error("openai", "The ask couldn't be read.")); return; }
                    string path = target.Split('?')[0].TrimEnd('/');
                    string format = path.EndsWith("/messages", StringComparison.Ordinal) ? "anthropic" : "openai";
                    string given, token = Token;
                    string offered = headers.TryGetValue("Authorization", out given) && given.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? given.Substring(7).Trim()
                        : headers.TryGetValue("x-api-key", out given) ? given.Trim() : null;
                    if (!Same(offered, token)) { Send(stream, 401, Error(format, "The brain hub's token is needed.")); return; }
                    if (method == "GET" && (path == "/v1/models" || path == "/models"))
                    {
                        Send(stream, 200, "{\"object\":\"list\",\"data\":[{\"id\":\"brainhub\",\"object\":\"model\",\"owned_by\":\"brainhub\",\"display_name\":\"Brain hub\",\"type\":\"model\"}]}");
                        return;
                    }
                    if (method != "POST" || !(path == "/v1/chat/completions" || path == "/chat/completions" || path == "/v1/messages" || path == "/messages")) { Send(stream, 404, Error(format, "Not here: " + method + " " + path)); return; }
                    object ask;
                    if (!PluginJson.TryParse(body, out ask) || PluginJson.Map(ask) == null) { Send(stream, 400, Error(format, "The ask isn't JSON.")); return; }
                    string agent;
                    headers.TryGetValue("User-Agent", out agent);
                    client.ReceiveTimeout = 0;
                    Answer(stream, format, PluginJson.Map(ask), From(agent));
                }
                catch (IOException) { }
                catch (SocketException) { }
                catch (ObjectDisposedException) { }
                catch (Exception error) { Brain.Caught(error); }
            }
        }

        // The app that asked, from its own User-Agent.
        internal static string From(string agent)
        {
            string a = (agent ?? "").ToLowerInvariant();
            if (a.Contains("claude-cli") || a.Contains("claude-code")) return "Claude Code";
            if (a.Contains("continue")) return "Continue";
            if (a.Contains("cline")) return "Cline";
            if (a.Contains("cursor")) return "Cursor";
            if (a.Length == 0) return "An app";
            string first = agent.Split(' ', '/')[0];
            return first.Length > 24 ? first.Substring(0, 24) : first;
        }

        private static string Error(string format, string message)
        {
            return format == "anthropic"
                ? "{\"type\":\"error\",\"error\":{\"type\":\"api_error\",\"message\":" + PluginJson.Quote(message) + "}}"
                : "{\"error\":{\"message\":" + PluginJson.Quote(message) + ",\"type\":\"brainhub_error\"}}";
        }

        // ---- The chain ----

        // An answer from one link, or why it passed.
        private sealed class Tried
        {
            internal int Status;
            internal string Body, Why, Detail;
            internal Dictionary<string, object> Read;
        }

        private void Answer(Stream stream, string format, Dictionary<string, object> ask, string from)
        {
            HubRules now = Rules;
            HubAsk row = new HubAsk { At = DateTime.UtcNow, From = from, Format = format, Stream = PluginJson.Flag(ask, "stream") == true };
            System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
            List<HubLink> chain;
            lock (gate) chain = Links.FindAll(link => link.On);
            Tried kept = null;
            foreach (HubLink link in chain)
            {
                string resting = Resting(link);
                if (resting != null) { row.Passed.Add(new[] { link.Name, resting }); continue; }
                Tried tried = Try(link, format, ask, now);
                if (tried.Why == null || !now.Passing(tried.Why))
                {
                    row.Answered = link.Name;
                    kept = tried;
                    break;
                }
                row.Passed.Add(new[] { link.Name, tried.Why + (tried.Detail != null ? ", " + tried.Detail : "") });
            }
            row.Ms = took.ElapsedMilliseconds;
            Keep(row);
            if (kept == null)
            {
                List<string> said = row.Passed.ConvertAll(one => one[0] + ": " + one[1]);
                Send(stream, 502, Error(format, "No link answered." + (said.Count > 0 ? " " + string.Join("; ", said.ToArray()) : " No link is on.")));
                return;
            }
            if (kept.Why != null && kept.Read == null) { Send(stream, kept.Status > 0 ? kept.Status : 502, kept.Body ?? Error(format, kept.Why)); return; }
            if (row.Stream) SendStream(stream, format == "anthropic" ? AnthropicEvents(kept.Read) : OpenAiEvents(kept.Read));
            else Send(stream, 200, PluginJson.Write(kept.Read));
        }

        // Why a link is skipped without asking it: its own limits, or resting after one.
        private string Resting(HubLink link)
        {
            DateTime now = DateTime.UtcNow;
            lock (gate)
            {
                if (link.TodayIs != DateTime.Today) { link.TodayIs = DateTime.Today; link.Today = 0; }
                while (link.Recent.Count > 0 && now - link.Recent.Peek() > TimeSpan.FromMinutes(1)) link.Recent.Dequeue();
                if (link.OutUntil > now) return "quota or tokens out";
                if (link.CoolUntil > now) return "quota or tokens out, cooling " + Math.Ceiling((link.CoolUntil - now).TotalSeconds) + " s";
                if (link.Minute > 0 && link.Recent.Count >= link.Minute) return "quota or tokens out, " + link.Minute + " a minute";
                if (link.Day > 0 && link.Today >= link.Day) return "quota or tokens out, " + link.Day + " a day";
                link.Recent.Enqueue(now);
                link.Today++;
                return null;
            }
        }

        private Tried Try(HubLink link, string format, Dictionary<string, object> ask, HubRules now)
        {
            string at = link.Provider == "her" ? HerLocal() : link.Base;
            if (string.IsNullOrEmpty(at)) return new Tried { Why = "no connection", Detail = "not running" };
            bool same = link.Format == format;
            Dictionary<string, object> sent = same ? Copy(ask) : format == "openai" ? ToAnthropic(ask) : ToOpenAi(ask);
            sent["model"] = link.Model;
            sent.Remove("stream");
            sent.Remove("stream_options");
            string url = at.TrimEnd('/') + (link.Format == "anthropic" ? "/messages" : "/chat/completions");
            int status;
            string body;
            try { body = Post(url, link.Format, link.Local ? null : KeyOf(link.Id), PluginJson.Write(sent), now.Wait, out status); }
            catch (WebException error) { return new Tried { Why = "no connection", Detail = Short(error.Status.ToString()) }; }
            catch (IOException) { return new Tried { Why = "no connection" }; }
            if (status == 429 || status == 402)
            {
                lock (gate) link.CoolUntil = DateTime.UtcNow.AddSeconds(60);
                return new Tried { Why = "quota or tokens out", Detail = "status " + status, Status = status, Body = body };
            }
            string lower = (body ?? "").ToLowerInvariant();
            if (status == 413 || status == 400 && (lower.Contains("context") || lower.Contains("too long") || lower.Contains("maximum") || lower.Contains("too many tokens")))
                return new Tried { Why = "too long", Detail = "status " + status, Status = status, Body = body };
            if (status < 200 || status > 299) return new Tried { Why = "error", Detail = "status " + status, Status = status, Body = body };
            object parsed;
            if (!PluginJson.TryParse(body, out parsed) || PluginJson.Map(parsed) == null) return new Tried { Why = "error", Detail = "not JSON", Status = 502, Body = Error(format, "The link's answer wasn't JSON.") };
            Dictionary<string, object> read = PluginJson.Map(parsed);
            Dictionary<string, object> answer = same ? read : format == "anthropic" ? FromOpenAi(read) : FromAnthropic(read);
            string text, stop;
            Said(answer, format, out text, out stop);
            string refusal = Refused(answer, format, text, stop, now.Openings);
            if (refusal != null) return new Tried { Why = "refusal", Detail = refusal, Read = answer };
            if ((stop == "length" || stop == "max_tokens") && string.IsNullOrWhiteSpace(text) && !HasTools(answer, format))
                return new Tried { Why = "quota or tokens out", Detail = "no tokens left for an answer", Read = answer };
            return new Tried { Read = answer };
        }

        private static string Short(string text) { return text.Length > 40 ? text.Substring(0, 40) : text; }

#if CHECKS
        // A check's way in: one ask as the hub sends it.
        internal static string PostFor(string url, string json, string key = null) { int status; return Post(url, "openai", key, json, 10, out status); }
#endif

        // A request carrying nothing of hers: no app name, version or repo, only what the provider needs.
        private static string Post(string url, string format, string key, string json, int waitSeconds, out int status)
        {
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.Method = "POST";
            request.ContentType = "application/json";
            request.Timeout = request.ReadWriteTimeout = waitSeconds * 1000;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            if (format == "anthropic")
            {
                request.Headers["anthropic-version"] = "2023-06-01";
                if (key != null) request.Headers["x-api-key"] = key;
            }
            else if (key != null) request.Headers["Authorization"] = "Bearer " + key;
            byte[] bytes = new UTF8Encoding(false).GetBytes(json);
            request.ContentLength = bytes.Length;
            // A link with no key is a keyless brain: paced, and at the short, live pace, as another program waits on it.
            if (key == null) AskPace.Before(url, true);
            using (Stream into = request.GetRequestStream()) into.Write(bytes, 0, bytes.Length);
            HttpWebResponse response;
            try { response = (HttpWebResponse)request.GetResponse(); }
            catch (WebException error)
            {
                if (error.Response == null) throw;
                response = (HttpWebResponse)error.Response;
            }
            using (response)
            using (StreamReader reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
            {
                status = (int)response.StatusCode;
                return reader.ReadToEnd();
            }
        }

        private static bool HasTools(Dictionary<string, object> answer, string format)
        {
            if (format == "anthropic")
            {
                List<object> blocks = PluginJson.List(PluginJson.Get(answer, "content"));
                return blocks != null && blocks.Exists(one => PluginJson.Str(one, "type") == "tool_use");
            }
            object message = PluginJson.Get(First(answer), "message");
            return PluginJson.List(PluginJson.Get(message, "tool_calls")) != null && PluginJson.List(PluginJson.Get(message, "tool_calls")).Count > 0;
        }

        private static object First(Dictionary<string, object> answer)
        {
            List<object> choices = PluginJson.List(PluginJson.Get(answer, "choices"));
            return choices != null && choices.Count > 0 ? choices[0] : null;
        }

        // An answer's words and why it stopped, in its own format.
        private static void Said(Dictionary<string, object> answer, string format, out string text, out string stop)
        {
            if (format == "anthropic")
            {
                StringBuilder all = new StringBuilder();
                foreach (object block in PluginJson.List(PluginJson.Get(answer, "content")) ?? new List<object>())
                    if (PluginJson.Str(block, "type") == "text") all.Append(PluginJson.Str(block, "text"));
                text = all.ToString();
                stop = PluginJson.Str(answer, "stop_reason");
                return;
            }
            object first = First(answer);
            text = Words(PluginJson.Get(PluginJson.Get(first, "message"), "content"));
            stop = PluginJson.Str(first, "finish_reason");
        }

        // A refusal by the provider's own signal, or one of the openings the rules name.
        private static string Refused(Dictionary<string, object> answer, string format, string text, string stop, List<string> openings)
        {
            if (stop == "refusal") return "stop reason";
            if (stop == "content_filter") return "content filter";
            if (format == "openai" && !string.IsNullOrWhiteSpace(PluginJson.Str(PluginJson.Get(First(answer), "message"), "refusal"))) return "refusal field";
            // Curly and straight apostrophes read the same.
            string said = (text ?? "").TrimStart(' ', '\n', '\r', '\t', '"', '*').Replace('’', '\'');
            foreach (string opening in openings)
                if (opening.Length > 0 && said.StartsWith(opening.Replace('’', '\''), StringComparison.OrdinalIgnoreCase)) return "\"" + opening + "\"";
            return null;
        }

        // ---- Formats ----

        private static Dictionary<string, object> Copy(Dictionary<string, object> ask)
        {
            object copied;
            PluginJson.TryParse(PluginJson.Write(ask), out copied);
            return PluginJson.Map(copied);
        }

        // Words of a message's content: a string, or its text parts.
        private static string Words(object content)
        {
            if (content == null) return "";
            string plain = content as string;
            if (plain != null) return plain;
            StringBuilder all = new StringBuilder();
            foreach (object part in PluginJson.List(content) ?? new List<object>())
            {
                string kind = PluginJson.Str(part, "type");
                if (kind == "text") all.Append(PluginJson.Str(part, "text"));
                else if (kind == "tool_result") all.Append(Words(PluginJson.Get(part, "content")));
            }
            return all.ToString();
        }

        // An OpenAI ask for an Anthropic link: its words, system apart.
        private static Dictionary<string, object> ToAnthropic(Dictionary<string, object> ask)
        {
            StringBuilder system = new StringBuilder();
            List<object> messages = new List<object>();
            foreach (object one in PluginJson.List(PluginJson.Get(ask, "messages")) ?? new List<object>())
            {
                string role = PluginJson.Str(one, "role"), words = Words(PluginJson.Get(one, "content"));
                if (role == "system" || role == "developer") { system.Append(system.Length > 0 ? "\n\n" : "").Append(words); continue; }
                messages.Add(PluginJson.Make("role", role == "assistant" ? "assistant" : "user", "content", words.Length > 0 ? words : "..."));
            }
            object most = PluginJson.Get(ask, "max_tokens") ?? PluginJson.Get(ask, "max_completion_tokens") ?? 4096.0;
            Dictionary<string, object> sent = PluginJson.Make("messages", messages, "max_tokens", most);
            if (system.Length > 0) sent["system"] = system.ToString();
            if (PluginJson.Get(ask, "temperature") != null) sent["temperature"] = PluginJson.Get(ask, "temperature");
            return sent;
        }

        // An Anthropic ask for an OpenAI link: its words, system first.
        private static Dictionary<string, object> ToOpenAi(Dictionary<string, object> ask)
        {
            List<object> messages = new List<object>();
            string system = Words(PluginJson.Get(ask, "system"));
            if (system.Length > 0) messages.Add(PluginJson.Make("role", "system", "content", system));
            foreach (object one in PluginJson.List(PluginJson.Get(ask, "messages")) ?? new List<object>())
                messages.Add(PluginJson.Make("role", PluginJson.Str(one, "role") == "assistant" ? "assistant" : "user", "content", Words(PluginJson.Get(one, "content"))));
            Dictionary<string, object> sent = PluginJson.Make("messages", messages);
            if (PluginJson.Get(ask, "max_tokens") != null) sent["max_tokens"] = PluginJson.Get(ask, "max_tokens");
            if (PluginJson.Get(ask, "temperature") != null) sent["temperature"] = PluginJson.Get(ask, "temperature");
            return sent;
        }

        // An OpenAI answer as Anthropic's.
        private static Dictionary<string, object> FromOpenAi(Dictionary<string, object> read)
        {
            object first = First(read), usage = PluginJson.Get(read, "usage");
            string stop = PluginJson.Str(first, "finish_reason");
            return PluginJson.Make("id", "msg_" + Guid.NewGuid().ToString("N").Substring(0, 20), "type", "message", "role", "assistant", "model", "brainhub",
                "content", new List<object> { PluginJson.Make("type", "text", "text", Words(PluginJson.Get(PluginJson.Get(first, "message"), "content"))) },
                "stop_reason", stop == "length" ? "max_tokens" : stop == "content_filter" ? "refusal" : stop == "tool_calls" ? "tool_use" : "end_turn", "stop_sequence", null,
                "usage", PluginJson.Make("input_tokens", PluginJson.Get(usage, "prompt_tokens") ?? 0.0, "output_tokens", PluginJson.Get(usage, "completion_tokens") ?? 0.0));
        }

        // An Anthropic answer as OpenAI's.
        private static Dictionary<string, object> FromAnthropic(Dictionary<string, object> read)
        {
            string text, stop;
            Said(read, "anthropic", out text, out stop);
            object usage = PluginJson.Get(read, "usage");
            return PluginJson.Make("id", "chatcmpl-" + Guid.NewGuid().ToString("N").Substring(0, 20), "object", "chat.completion", "created", (double)DateTimeOffset.UtcNow.ToUnixTimeSeconds(), "model", "brainhub",
                "choices", new List<object> { PluginJson.Make("index", 0.0, "message", PluginJson.Make("role", "assistant", "content", text),
                    "finish_reason", stop == "max_tokens" ? "length" : stop == "refusal" ? "content_filter" : stop == "tool_use" ? "tool_calls" : "stop") },
                "usage", PluginJson.Make("prompt_tokens", PluginJson.Get(usage, "input_tokens") ?? 0.0, "completion_tokens", PluginJson.Get(usage, "output_tokens") ?? 0.0));
        }

        // A whole OpenAI answer as its stream: the words and any tool calls, the finish, then done.
        private static string OpenAiEvents(Dictionary<string, object> read)
        {
            object first = First(read), message = PluginJson.Get(first, "message");
            string id = PluginJson.Str(read, "id") ?? "chatcmpl-hub", model = PluginJson.Str(read, "model") ?? "brainhub";
            double created = PluginJson.Get(read, "created") is double ? (double)PluginJson.Get(read, "created") : DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            Func<object, object, string> chunk = delegate(object delta, object finish)
            {
                return "data: " + PluginJson.Write(PluginJson.Make("id", id, "object", "chat.completion.chunk", "created", created, "model", model,
                    "choices", new List<object> { PluginJson.Make("index", 0.0, "delta", delta, "finish_reason", finish) })) + "\n\n";
            };
            StringBuilder events = new StringBuilder();
            Dictionary<string, object> delta1 = PluginJson.Make("role", "assistant", "content", Words(PluginJson.Get(message, "content")));
            List<object> calls = PluginJson.List(PluginJson.Get(message, "tool_calls"));
            if (calls != null && calls.Count > 0)
            {
                List<object> indexed = new List<object>();
                for (int i = 0; i < calls.Count; i++)
                {
                    Dictionary<string, object> call = Copy(PluginJson.Map(calls[i]));
                    if (call == null) continue;
                    call["index"] = (double)i;
                    indexed.Add(call);
                }
                delta1["tool_calls"] = indexed;
            }
            events.Append(chunk(delta1, null));
            events.Append(chunk(PluginJson.Make(), PluginJson.Str(first, "finish_reason") ?? "stop"));
            events.Append("data: [DONE]\n\n");
            return events.ToString();
        }

        // A whole Anthropic answer as its stream: the message, each block's start, delta and stop, then the end.
        private static string AnthropicEvents(Dictionary<string, object> read)
        {
            StringBuilder events = new StringBuilder();
            Action<string, object> one = delegate(string name, object data) { events.Append("event: ").Append(name).Append("\ndata: ").Append(PluginJson.Write(data)).Append("\n\n"); };
            Dictionary<string, object> start = Copy(read);
            List<object> blocks = PluginJson.List(PluginJson.Get(read, "content")) ?? new List<object>();
            start["content"] = new List<object>();
            start["stop_reason"] = null;
            one("message_start", PluginJson.Make("type", "message_start", "message", start));
            for (int i = 0; i < blocks.Count; i++)
            {
                string kind = PluginJson.Str(blocks[i], "type");
                if (kind == "tool_use")
                {
                    one("content_block_start", PluginJson.Make("type", "content_block_start", "index", (double)i, "content_block", PluginJson.Make("type", "tool_use", "id", PluginJson.Str(blocks[i], "id"), "name", PluginJson.Str(blocks[i], "name"), "input", PluginJson.Make())));
                    one("content_block_delta", PluginJson.Make("type", "content_block_delta", "index", (double)i, "delta", PluginJson.Make("type", "input_json_delta", "partial_json", PluginJson.Write(PluginJson.Get(blocks[i], "input") ?? PluginJson.Make()))));
                }
                else if (kind == "thinking")
                {
                    one("content_block_start", PluginJson.Make("type", "content_block_start", "index", (double)i, "content_block", PluginJson.Make("type", "thinking", "thinking", "")));
                    one("content_block_delta", PluginJson.Make("type", "content_block_delta", "index", (double)i, "delta", PluginJson.Make("type", "thinking_delta", "thinking", PluginJson.Str(blocks[i], "thinking") ?? "")));
                    if (PluginJson.Str(blocks[i], "signature") != null) one("content_block_delta", PluginJson.Make("type", "content_block_delta", "index", (double)i, "delta", PluginJson.Make("type", "signature_delta", "signature", PluginJson.Str(blocks[i], "signature"))));
                }
                else
                {
                    one("content_block_start", PluginJson.Make("type", "content_block_start", "index", (double)i, "content_block", PluginJson.Make("type", "text", "text", "")));
                    one("content_block_delta", PluginJson.Make("type", "content_block_delta", "index", (double)i, "delta", PluginJson.Make("type", "text_delta", "text", PluginJson.Str(blocks[i], "text") ?? "")));
                }
                one("content_block_stop", PluginJson.Make("type", "content_block_stop", "index", (double)i));
            }
            object usage = PluginJson.Get(read, "usage");
            one("message_delta", PluginJson.Make("type", "message_delta", "delta", PluginJson.Make("stop_reason", PluginJson.Str(read, "stop_reason") ?? "end_turn", "stop_sequence", null),
                "usage", PluginJson.Make("output_tokens", PluginJson.Get(usage, "output_tokens") ?? 0.0)));
            one("message_stop", PluginJson.Make("type", "message_stop"));
            return events.ToString();
        }

        // ---- The log ----

        // Kept in memory for the window and as a line in asks.txt: who, when, who answered, why each passed. Never a key
        // or the ask's words.
        private void Keep(HubAsk row)
        {
            lock (gate)
            {
                Asks.Insert(0, row);
                if (Asks.Count > 100) Asks.RemoveRange(100, Asks.Count - 100);
            }
            try
            {
                string passed = string.Join("; ", row.Passed.ConvertAll(one => one[0] + " " + one[1]).ToArray());
                File.AppendAllText(Path.Combine(Folder, LogFile), row.At.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "\t" + row.From + "\t" + row.Format + "\t" + (row.Stream ? "stream" : "once")
                    + "\t" + (row.Answered ?? "no link") + "\t" + row.Ms + " ms" + (passed.Length > 0 ? "\tpassed: " + passed : "") + "\n", new UTF8Encoding(false));
            }
            catch (IOException) { }
            Action told = Changed;
            if (told != null) try { told(); } catch (Exception error) { Brain.Caught(error); }
        }

        // ---- Continue ----

        internal string ContinueEntry()
        {
            return "  - name: Brain hub\n    provider: openai\n    model: brainhub\n    apiBase: " + Address + "\n    apiKey: " + Token + "\n    roles:\n      - chat\n      - edit\n      - apply\n";
        }

        internal string ContinueConfig()
        {
            return "name: DesktopNeon brain hub\nversion: 1.0.0\nschema: v1\nmodels:\n" + ContinueEntry();
        }
    }
}
#endif
