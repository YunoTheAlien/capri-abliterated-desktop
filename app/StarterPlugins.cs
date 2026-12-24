using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace DesktopNeon
{
    // DesktopNeon's own starter plug-ins (Email, Notion, Linear, Cognition engine, the Planner, the Budget), recorded in keys\plugins\starters.txt as "id hash" lines,
    // gated like the sign-ins: only a plug-in on it, unchanged, may name one of her own servers (Plugins.BuiltIns).
    internal sealed partial class Mods
    {
        // The record's folder; the checks set their own.
        internal static string StartersFolder;
        // Laid in at her start; the checks make their own.
        internal static bool WithStarters;
        internal const string MailStarter = "email", PlannerStarter = "planner", BudgetStarter = "budget", LearnStarter = "languages", HubStarter = "brainhub";

        // id, name, what it does, its server, its permissions, and who made it when not Capri.
        private static readonly string[][] Starters =
        {
            new[] { MailStarter, "Email", "Checks, searches and reads your email, and writes mail for you, asking before every send. Works with Gmail, iCloud, Yahoo, Fastmail and others through an app password.", "\"mail\":{\"type\":\"capri\",\"builtin\":\"mail\"}", "\"accounts\",\"send\",\"network\"", "Lachy (adapted)" },
            new[] { "notion", "Notion", "Searches, reads and edits your Notion pages and databases. You sign in to Notion in your browser.", "\"notion\":{\"type\":\"http\",\"url\":\"https://mcp.notion.com/mcp\"}", "\"accounts\",\"network\"", "Lachy (adapted)" },
            new[] { "linear", "Linear", "Finds, makes and updates your Linear issues and projects. You sign in to Linear in your browser.", "\"linear\":{\"type\":\"http\",\"url\":\"https://mcp.linear.app/mcp\"}", "\"accounts\",\"network\"", "Lachy (adapted)" },
            new[] { Keyless.PluginId, "Cognition engine", "Free online brain: no account, no API key. Privacy focused: nothing personal is sent. Grows her lines; she and her mods think in the background. On from the start: it spends none of your usage.", "\"" + Keyless.PluginId + "\":{\"type\":\"capri\",\"builtin\":\"" + Keyless.PluginId + "\"}", "\"network\"" },
            new[] { PlannerStarter, "Planner", "Plan games and projects as cards, lines and workspaces, built on StoryBoard.", "\"" + PlannerStarter + "\":{\"type\":\"capri\",\"builtin\":\"" + PlannerStarter + "\"}", "", "YunoTheAlien" },
            new[] { LearnStarter, "Languages", "Learn a language as a card fight: each card a foe, places as decks, a story whose words turn into the language.", "\"" + LearnStarter + "\":{\"type\":\"capri\",\"builtin\":\"" + LearnStarter + "\"}", "", "YunoTheAlien" },
            new[] { BudgetStarter, "Budget", "Your pay, bills and spending, what is left each week, and a savings fund for your wants.", "\"" + BudgetStarter + "\":{\"type\":\"capri\",\"builtin\":\"" + BudgetStarter + "\"}", "", "YunoTheAlien" },
            new[] { HubStarter, "Brain hub", "One address on this PC for your coding apps, passing each ask down your own chain of API keys and local brains.", "\"" + HubStarter + "\":{\"type\":\"capri\",\"builtin\":\"" + HubStarter + "\"}", "\"network\"", "YunoTheAlien" }
        };

        // The Planner's and the Budget's plug-ins, laid in and switched on.
        internal bool PlannerOn { get { return StarterOn(PlannerStarter); } }
        internal bool BudgetOn { get { return StarterOn(BudgetStarter); } }
        internal bool LearnOn { get { return StarterOn(LearnStarter); } }
        internal bool HubOn { get { return TilesRead().Hub; } }
#if CHECKS
        // The thread the starters' plug-in list was last read on, and how often, for the checks that it is off her window.
        internal static int HubReadOn, TilesReads;
#endif

        // The starters' tiles from one read of the plug-in list, which opens every package. Writes is the write it was
        // read after, so a read older than a later write is not kept.
        internal sealed class StarterTiles { internal bool Planner, Budget, Learn, Hub, Failed; internal int Writes; internal Mods Of; }

        internal StarterTiles TilesRead()
        {
#if CHECKS
            HubReadOn = System.Threading.Thread.CurrentThread.ManagedThreadId;
            System.Threading.Interlocked.Increment(ref TilesReads);
#endif
            int writes = PluginWrites;
            List<PluginInfo> all;
            bool failed = false;
            try { all = InstalledPlugins(); }
            catch (IOException) { all = new List<PluginInfo>(); failed = true; }
            // The hub is laid in only as a plug-in: a check run that lays none doesn't count it on.
            bool hubLaid = all.Exists(one => one.Id == HubStarter);
            return new StarterTiles { Planner = StarterOn(all, PlannerStarter), Budget = StarterOn(all, BudgetStarter), Learn = StarterOn(all, LearnStarter), Hub = hubLaid && StarterOn(all, HubStarter), Writes = writes, Of = this, Failed = failed };
        }

        private bool StarterOn(string id)
        {
            List<PluginInfo> all;
            try { all = InstalledPlugins(); }
            catch (IOException) { all = new List<PluginInfo>(); }
            return StarterOn(all, id);
        }

        private static bool StarterOn(List<PluginInfo> all, string id)
        {
            PluginInfo starter = all.Find(one => one.Id == id);
#if CHECKS
            // A check run lays no starters, so the tile shows for her tools' checks unless one lays its plug-in.
            if (SmokeRun.Worker && starter == null) return true;
#endif
            return starter != null && !starter.Off;
        }

        // Each starter is laid in once, on install or update, off until they turn it on, and an off one starts and asks
        // nothing; the Cognition engine alone is laid in on, as it spends none of their usage. One already made, kept or
        // removed is never made again.
        internal void AddStarters()
        {
            Dictionary<string, string> made = StartersMade();
            bool wrote = false, learning = false;
            lock (pluginGate)
            {
                pluginWrites++;
                foreach (string[] starter in Starters)
                {
                    string id = starter[0], file = Path.Combine(PluginFolder, id + PluginExtension);
                    // One still exactly as she laid it is laid again when its name or words change (Better conversations
                    // became Cognition engine); one they changed or removed is left alone.
                    bool relay = made.ContainsKey(id) && File.Exists(file) && HashOf(File.ReadAllBytes(file)) == made[id];
                    if (!relay && (made.ContainsKey(id) || File.Exists(file))) continue;
                    try
                    {
                        Directory.CreateDirectory(PluginFolder);
                        string manifest = "{\"name\":\"" + id + "\",\"displayName\":\"" + starter[1] + "\",\"version\":\"1.0.0\",\"author\":{\"name\":\"" + (starter.Length > 5 ? starter[5] : "Capri") + "\"},\"description\":" + PluginJson.Quote(starter[2])
                            + ",\"capri\":{\"permissions\":[" + starter[4] + "]}}";
                        string servers = "{\"mcpServers\":{" + starter[3] + "}}";
                        byte[] all = StarterZip(manifest, servers);
                        if (relay && HashOf(all) == made[id]) continue;
                        // Turned on, it stays on: her approval moves to the new copy.
                        string was;
                        if (relay && Approved().TryGetValue(ApprovalOf(id), out was) && was == made[id]) Approve(ApprovalOf(id), HashOf(all));
                        string place = PluginPlace(id);
                        if (place != null) Replacing(file, Path.GetDirectoryName(place));
                        File.WriteAllBytes(file, all);
                        if (!relay && id == Keyless.PluginId) learning = true;
                        made[id] = HashOf(all);
                        wrote = true;
                    }
                    catch (IOException error) { Brain.Log("mods", -1, error.Message); }
                    catch (UnauthorizedAccessException error) { Brain.Log("mods", -1, error.Message); }
                }
                pluginWrites++;
            }
            if (!wrote) return;
            try
            {
                WriteStarters(made);
                // Laid in while her mods are still being made, it is switched on once they are (LearningOn).
                if (learning) { LearningLaid = true; if (All != null) LearningOn(); }
            }
            catch (IOException error) { Brain.Log("mods", -1, error.Message); }
            catch (UnauthorizedAccessException error) { Brain.Log("mods", -1, error.Message); }
        }

        internal bool LearningLaid;

        // The Cognition engine just laid in is switched on, as it spends none of their usage.
        internal void LearningOn()
        {
            if (!LearningLaid) return;
            LearningLaid = false;
            try { if (SetPlugin(Keyless.PluginId, true, delegate { return true; })) Brain.Log("conversations", -1, "Cognition engine laid in on, as it spends none of their usage"); }
            catch (IOException error) { Brain.Log("mods", -1, error.Message); }
        }

        // The same bytes every time: fixed entry times, so its hash is the one recorded.
        private static byte[] StarterZip(string manifest, string servers)
        {
            using (MemoryStream bytes = new MemoryStream())
            {
                using (ZipArchive zip = new ZipArchive(bytes, ZipArchiveMode.Create, true))
                    foreach (string[] entry in new[] { new[] { ".claude-plugin/plugin.json", manifest }, new[] { ".mcp.json", servers } })
                    {
                        ZipArchiveEntry made = zip.CreateEntry(entry[0]);
                        made.LastWriteTime = new DateTimeOffset(2026, 11, 22, 0, 0, 0, TimeSpan.Zero);
                        using (Stream into = made.Open())
                        {
                            byte[] text = new UTF8Encoding(false).GetBytes(entry[1]);
                            into.Write(text, 0, text.Length);
                        }
                    }
                return bytes.ToArray();
            }
        }

        // The section a tile sits in now, as they named it (they may have moved it); its stock section's name until known.
        internal static Func<string, string, string> TileSection;
        private static string TileIn(string app, string asks, string stock) { string named = TileSection == null ? null : TileSection(app, asks); return string.IsNullOrEmpty(named) ? stock : named; }

        // A starter's row, while it is off: what turning it on asks of them.
        internal static string StarterAbout(PluginInfo plugin)
        {
            if (plugin == null || !OwnMade(plugin.Id, plugin.Hash)) return null;
            if (Array.Exists(plugin.Servers, one => one.BuiltIn == "mail")) return "Turn it on, then give her an app password.";
            if (Array.Exists(plugin.Servers, one => one.BuiltIn == Keyless.PluginId)) return "Turn it on to let her grow her lines online. Nothing is sent until then.";
            if (Array.Exists(plugin.Servers, one => one.BuiltIn == PlannerStarter)) return "Turn it on to put its tile in " + TileIn("planner", "productivity", "Productivity") + ".";
            if (Array.Exists(plugin.Servers, one => one.BuiltIn == BudgetStarter)) return "Turn it on to put its tile in " + TileIn("budget", "productivity", "Productivity") + ".";
            if (Array.Exists(plugin.Servers, one => one.BuiltIn == LearnStarter)) return "Turn it on to put its tile in " + TileIn("languages", "learning", "Learning") + ".";
            if (Array.Exists(plugin.Servers, one => one.BuiltIn == HubStarter)) return "Turn it on to put its tile in " + TileIn("brainhub", "homelab", "Homelab") + ".";
            if (Array.Exists(plugin.Servers, one => one.Online)) return "Turn it on, then sign in, in your browser.";
            return null;
        }

        private static string StartersFile
        {
            get
            {
                string at = StartersFolder ?? McpSignIn.Home;
                return at == null ? null : Path.Combine(at, "starters.txt");
            }
        }

        internal static Dictionary<string, string> StartersMade()
        {
            Dictionary<string, string> made = new Dictionary<string, string>(StringComparer.Ordinal);
            string file = StartersFile;
            try
            {
                if (file == null || !File.Exists(file)) return made;
                foreach (string line in File.ReadAllLines(file))
                {
                    string[] parts = line.Trim().Split(' ');
                    if (parts.Length == 2) made[parts[0]] = parts[1];
                }
            }
            catch (IOException error) { Brain.Log("mods", -1, error.Message); }
            catch (UnauthorizedAccessException error) { Brain.Log("mods", -1, error.Message); }
            return made;
        }

        private static void WriteStarters(Dictionary<string, string> made)
        {
            string file = StartersFile;
            if (file == null) return;
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, string> pair in made) lines.Add(pair.Key + " " + pair.Value);
            McpSignIn.Gate(Path.GetDirectoryName(file));
            File.WriteAllLines(file, lines.ToArray());
        }

        // The mail setup's fields read into an account: the servers she knows for an address, or the ones typed.
        internal static MailAccount MailFromForm(string address, string password, string incoming, string outgoing, out string problem)
        {
            address = (address ?? "").Trim();
            problem = MailAccount.Unsupported(address);
            if (problem != null) return null;
            MailAccount account = MailAccount.ForAddress(address);
            if (!account.Known)
            {
                int port;
                string host = Host(incoming, 993, out port);
                account.ImapHost = host;
                account.ImapPort = port;
                host = Host(outgoing, 587, out port);
                account.SmtpHost = host;
                account.SmtpPort = port;
                account.SmtpImplicitTls = port == 465;
                account.Password = password ?? "";
            }
            else account.Password = (password ?? "").Replace(" ", "");
            return account;
        }

        private static string Host(string typed, int usual, out int port)
        {
            string text = (typed ?? "").Trim();
            port = usual;
            int colon = text.LastIndexOf(':');
            int given;
            if (colon > 0 && int.TryParse(text.Substring(colon + 1), out given) && given > 0 && given < 65536) { port = given; text = text.Substring(0, colon); }
            return text;
        }

        internal static bool NeedsHosts(string address)
        {
            address = (address ?? "").Trim();
            return address.IndexOf('@') > 0 && MailAccount.Unsupported(address) == null && !MailAccount.ForAddress(address).Known;
        }

        internal static string MailSetupHelp(string address)
        {
            string domain = MailAccount.Domain(address ?? "");
            if (domain == "gmail.com" || domain == "googlemail.com") return "Gmail: turn on 2-Step Verification, then make an app password at myaccount.google.com/apppasswords.";
            if (domain == "icloud.com" || domain == "me.com" || domain == "mac.com") return "iCloud: make an app-specific password at account.apple.com, under Sign-In and Security.";
            if (domain.StartsWith("yahoo.", StringComparison.Ordinal) || domain == "aol.com") return "Yahoo and AOL: make an app password under Account Security in your account settings.";
            if (domain == "fastmail.com" || domain == "fastmail.fm") return "Fastmail: make an app password under Settings, Privacy & Security.";
            return "Make an app password in your email account's security settings. DesktopNeon never uses your normal password.";
        }

        // A fresh install gets all three, none approved but the Cognition engine, each on her record as hers; an update lays in nothing again, keeps one
        // they turned on and never brings back one they took out.
#if CHECKS
        internal static void CheckStarters(List<string> checks, string output)
        {
            string data = Path.Combine(output, "starters-" + Guid.NewGuid().ToString("N").Substring(0, 6)), startersWas = StartersFolder, keptWas = ModDirectory.KeptFolder;
            try
            {
                Directory.CreateDirectory(data);
                StartersFolder = Path.Combine(data, "keys");
                Mods mods = new Mods(data);
                mods.AddStarters();
                List<PluginInfo> fresh = mods.InstalledPlugins();
                PluginInfo email = fresh.Find(one => one.Id == MailStarter);
                PluginInfo talk = fresh.Find(one => one.Id == Keyless.PluginId);
                PluginInfo planner = fresh.Find(one => one.Id == PlannerStarter), budget = fresh.Find(one => one.Id == BudgetStarter);
                if (fresh.Count != 8 || !fresh.Exists(one => one.Id == LearnStarter) || !fresh.Exists(one => one.Id == HubStarter) || email == null || talk == null || planner == null || budget == null || !fresh.Exists(one => one.Id == "notion") || !fresh.Exists(one => one.Id == "linear"))
                    throw new Exception("A fresh install didn't get the eight starters: " + string.Join(", ", fresh.ConvertAll(one => one.Id).ToArray()));
                foreach (PluginInfo one in fresh)
                    if (!OwnMade(one.Id, one.Hash) || mods.Approved().ContainsKey(ApprovalOf(one.Id)) != (one.Id == Keyless.PluginId) || StarterAbout(one) == null)
                        throw new Exception("A starter wasn't laid in as hers, off but the Cognition engine: " + one.Id + ", hers " + OwnMade(one.Id, one.Hash) + ", approved " + mods.Approved().ContainsKey(ApprovalOf(one.Id)));
                // The Planner is a plug-in of the owner's: off until turned on, its tile hidden until then.
                if (planner.Author != "YunoTheAlien" || planner.Servers.Length != 1 || planner.Servers[0].BuiltIn != PlannerStarter || !planner.Off || mods.PlannerOn)
                    throw new Exception("The Planner wasn't laid in as YunoTheAlien's plug-in, off: author " + planner.Author + ", off " + planner.Off + ", on " + mods.PlannerOn);
                if (!mods.SetPlugin(PlannerStarter, true, delegate { return true; })) throw new Exception("The Planner's plug-in wouldn't turn on.");
                if (!mods.PlannerOn) throw new Exception("The Planner's plug-in turned on didn't bring its tile.");
                if (budget.Author != "YunoTheAlien" || budget.Servers.Length != 1 || budget.Servers[0].BuiltIn != BudgetStarter || !budget.Off || mods.BudgetOn)
                    throw new Exception("The Budget wasn't laid in as YunoTheAlien's plug-in, off: author " + budget.Author + ", off " + budget.Off + ", on " + mods.BudgetOn);
                if (!mods.SetPlugin(BudgetStarter, true, delegate { return true; }) || !mods.BudgetOn) throw new Exception("The Budget's plug-in turned on didn't bring its tile.");
                // Email, Notion and Linear came from upstream and were adapted: they carry his credit.
                foreach (PluginInfo one in new[] { email, fresh.Find(p => p.Id == "notion"), fresh.Find(p => p.Id == "linear") })
                    if (one.Author != "Lachy (adapted)") throw new Exception(one.Id + " doesn't credit Lachy: " + one.Author);
                if (email.Servers.Length != 1 || email.Servers[0].BuiltIn != "mail" || !Array.Exists(email.Reaches, one => one.Contains("asks you every time before it sends one")))
                    throw new Exception("Email didn't keep her mail tools: " + string.Join(" / ", email.Reaches));
                if (talk.Servers.Length != 1 || talk.Servers[0].BuiltIn != Keyless.PluginId || talk.Off || talk.Description == null || !talk.Description.Contains("On from the start") || !Array.Exists(talk.Reaches, one => one.Contains("kilo.ai/terms")))
                    throw new Exception("Cognition engine wasn't laid in on, as her own, saying it's on from the start and naming Kilo's terms.");
                DateTime written = File.GetLastWriteTimeUtc(Path.Combine(mods.PluginFolder, "notion" + PluginExtension));
                mods.Approve(ApprovalOf("notion"), fresh.Find(one => one.Id == "notion").Hash);
                mods.RemovePlugin("linear");
                mods.AddStarters();
                List<PluginInfo> updated = mods.InstalledPlugins();
                PluginInfo notion = updated.Find(one => one.Id == "notion");
                if (updated.Exists(one => one.Id == "linear") || notion == null || notion.Changed || File.GetLastWriteTimeUtc(Path.Combine(mods.PluginFolder, "notion" + PluginExtension)) != written || !mods.Approved().ContainsKey(ApprovalOf("notion")))
                    throw new Exception("An update brought back a starter they took out, or touched one they turned on: " + string.Join(", ", updated.ConvertAll(one => one.Id + (one.Changed ? " (off)" : " (on)")).ToArray()));
                // An older copy of hers, still as laid and turned on, is laid again with today's words and stays on.
                string talkFile = Path.Combine(mods.PluginFolder, Keyless.PluginId + PluginExtension);
                byte[] older = StarterZip("{\"name\":\"" + Keyless.PluginId + "\",\"displayName\":\"Better conversations\",\"version\":\"1.0.0\",\"author\":{\"name\":\"Capri\"},\"description\":\"More varied talk.\",\"capri\":{\"permissions\":[\"network\"]}}",
                    "{\"mcpServers\":{\"" + Keyless.PluginId + "\":{\"type\":\"capri\",\"builtin\":\"" + Keyless.PluginId + "\"}}}");
                File.WriteAllBytes(talkFile, older);
                Dictionary<string, string> record = StartersMade();
                record[Keyless.PluginId] = HashOf(older);
                WriteStarters(record);
                mods.Approve(ApprovalOf(Keyless.PluginId), HashOf(older));
                mods.AddStarters();
                PluginInfo relaid = mods.InstalledPlugins().Find(one => one.Id == Keyless.PluginId);
                string approvedNow;
                if (relaid == null || relaid.Description == null || !relaid.Description.Contains("Free online brain") || relaid.Changed || !OwnMade(relaid.Id, relaid.Hash)
                    || !mods.Approved().TryGetValue(ApprovalOf(Keyless.PluginId), out approvedNow) || approvedNow != relaid.Hash)
                    throw new Exception("An older Cognition engine wasn't laid again with its new words, or didn't stay on: " + (relaid == null ? "gone" : relaid.Description));
                checks.Add("PASS her starters: a fresh install gets Email, Notion, Linear, Cognition engine and the Planner (off but the Cognition engine, which is on as it spends none of their usage, each saying what it sends; the Planner YunoTheAlien's, its tile only while on), none approved and each on her record as hers, Email with her mail tools; an update lays in nothing again, keeps one they turned on as it was and never brings back one they took out");
            }
            finally
            {
                StartersFolder = startersWas;
                ModDirectory.KeptFolder = keptWas;
                try { Directory.Delete(data, true); } catch (Exception) { }
            }
        }
#endif

        // A plug-in Capri made herself, unchanged since.
        internal static bool OwnMade(string id, string hash)
        {
            string made;
            return id != null && hash != null && StartersMade().TryGetValue(id, out made) && made == hash;
        }
    }
}
