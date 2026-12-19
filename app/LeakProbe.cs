#if CHECKS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        private delegate bool WindowFound(IntPtr window, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumWindows(WindowFound found, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, WindowFound found, IntPtr data);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

        // What she holds at one moment: Windows' objects, managed memory after a full collection, her clock's entries and
        // her top-level windows by their kind, child windows counted under each.
        private sealed class LeakCensus
        {
            internal WindowUse Use;
            internal long Managed;
            internal string[] Jobs;
            internal readonly Dictionary<string, int> Windows = new Dictionary<string, int>(StringComparer.Ordinal);
            internal int Children;
        }

        private static LeakCensus TakeCensus()
        {
            for (int i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
            LeakCensus census = new LeakCensus { Use = WindowUse.Read(), Managed = GC.GetTotalMemory(true), Jobs = Clock.JobNames() };
            uint me;
            using (Process own = Process.GetCurrentProcess()) me = (uint)own.Id;
            int children = 0;
            WindowFound child = delegate(IntPtr window, IntPtr data) { children++; return true; };
            EnumWindows(delegate(IntPtr window, IntPtr data)
            {
                uint process;
                GetWindowThreadProcessId(window, out process);
                if (process != me) return true;
                Control control = Control.FromHandle(window);
                string kind;
                if (control != null) kind = control.GetType().Name + (control.Visible ? "" : " (hidden)");
                else { StringBuilder name = new StringBuilder(256); GetClassName(window, name, 256); kind = "class " + name; }
                int was;
                census.Windows.TryGetValue(kind, out was);
                census.Windows[kind] = was + 1;
                EnumChildWindows(window, child, IntPtr.Zero);
                return true;
            }, IntPtr.Zero);
            census.Children = children;
            return census;
        }

        // From one census to the next: the totals, then each window kind and clock entry that came or went.
        private static string CensusChange(LeakCensus was, LeakCensus now, int times)
        {
            Func<long, string> per = delegate(long change) { return times > 1 ? change + " (" + (change / (double)times).ToString("0.00") + " each)" : change.ToString(); };
            StringBuilder said = new StringBuilder();
            said.Append("USER ").Append(per(now.Use.User - was.Use.User)).Append(", GDI ").Append(per(now.Use.Gdi - was.Use.Gdi))
                .Append(", handles ").Append(per(now.Use.Handles - was.Use.Handles)).Append(", child windows ").Append(per(now.Children - was.Children))
                .Append(", managed KB ").Append(per((now.Managed - was.Managed) >> 10)).Append(", private MB ").Append(per((now.Use.Private - was.Use.Private) >> 20))
                .Append(", clock entries ").Append(per(now.Jobs.Length - was.Jobs.Length));
            List<string> kinds = new List<string>(now.Windows.Keys);
            foreach (string kind in was.Windows.Keys) if (!kinds.Contains(kind)) kinds.Add(kind);
            kinds.Sort(StringComparer.Ordinal);
            foreach (string kind in kinds)
            {
                int before, after;
                was.Windows.TryGetValue(kind, out before);
                now.Windows.TryGetValue(kind, out after);
                if (before != after) said.Append("; ").Append(kind).Append(" ").Append(before).Append(" to ").Append(after);
            }
            List<string> came = new List<string>(now.Jobs), gone = new List<string>(was.Jobs);
            came.RemoveAll(one => Array.IndexOf(was.Jobs, one) >= 0);
            gone.RemoveAll(one => Array.IndexOf(now.Jobs, one) >= 0);
            if (came.Count > 0) said.Append("; clock entries added: ").Append(string.Join(", ", came.GetRange(0, Math.Min(12, came.Count)).ToArray())).Append(came.Count > 12 ? " and " + (came.Count - 12) + " more" : "");
            if (gone.Count > 0) said.Append("; clock entries gone: ").Append(gone.Count);
            return said.ToString();
        }

        private static string CensusSaid(LeakCensus census)
        {
            List<string> kinds = new List<string>();
            foreach (KeyValuePair<string, int> one in census.Windows) kinds.Add(one.Key + " " + one.Value);
            kinds.Sort(StringComparer.Ordinal);
            return census.Use + ", managed " + (census.Managed >> 20) + " MB, child windows " + census.Children + ", clock entries " + census.Jobs.Length
                + Environment.NewLine + "  windows: " + string.Join(", ", kinds.ToArray());
        }

        // Each common action done 60 times after 5 to settle, and four idle minutes, each measured by a census before
        // and after. Findings for leak-probe.txt, never a verdict; run by name only (ProbeLeaks).
        private void ProbeLeaks(List<string> checks, string output)
        {
            List<string> report = new List<string>();
            Action pump = delegate { for (int k = 0; k < 4; k++) { Application.DoEvents(); System.Threading.Thread.Sleep(10); } };
            string sectionWas = ToolSection;
            bool mainframeWas = mainframe.Visible;
            List<string> sections = new List<string>();
            // A fresh profile uses the stock sections without saving a custom list.
            foreach (KeyValuePair<string, string> section in Sections) sections.Add(section.Key);
            if (sections.Count == 0) sections.Add(Uncategorised);
            int idleMinutes;
            if (!int.TryParse(Environment.GetEnvironmentVariable("CAPRI_LEAK_IDLE_MINUTES"), out idleMinutes) || idleMinutes < 0) idleMinutes = 4;
            if (!mainframe.Visible) mainframe.Show();
            pump();
            LeakCensus start = TakeCensus();
            report.Add("Start: " + CensusSaid(start));
            int turn = 0;
            List<KeyValuePair<string, Action>> acts = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("her right-click menu alone opened and closed", delegate { menu.Show(new Point(40, 40)); pump(); menu.Close(); pump(); }),
                new KeyValuePair<string, Action>("her right-click menu and Interactions opened and closed", delegate
                {
                    menu.Show(new Point(40, 40));
                    interactionsItem.ShowDropDown();
                    pump();
                    menu.Close();
                    pump();
                }),
                new KeyValuePair<string, Action>("Touch refilled, not shown", delegate { FillTouch(); pump(); }),
                new KeyValuePair<string, Action>("the TAMAGOTCHI strip's social ring list dropped and closed", delegate { if (!mainframe.ProbePetList(-1, "social")) throw new Exception("no list dropped"); pump(); }),
                new KeyValuePair<string, Action>("the Tamagotchi page's Touch tile list dropped and closed", delegate { if (!mainframe.ProbePetList(3, null)) throw new Exception("no list dropped"); pump(); }),
                new KeyValuePair<string, Action>("the Tamagotchi page's Play tile list dropped and closed", delegate { if (!mainframe.ProbePetList(4, null)) throw new Exception("no list dropped"); pump(); }),
                new KeyValuePair<string, Action>("Touch's list replaced while showing, both closed", delegate { string stayed = mainframe.ProbePetListReplaced(); if (stayed != null) throw new Exception(stayed); pump(); }),
                new KeyValuePair<string, Action>("her right-click menu, Interactions and Touch opened and closed", delegate
                {
                    menu.Show(new Point(40, 40));
                    interactionsItem.ShowDropDown();
                    touchItem.ShowDropDown();
                    pump();
                    menu.Close();
                    pump();
                }),
                new KeyValuePair<string, Action>("TOOLS section changed and filled", delegate
                {
                    ToolSection = sections[turn++ % sections.Count];
                    mainframe.FillTools();
                    pump();
                }),
                new KeyValuePair<string, Action>("Settings page shown and back", delegate { mainframe.ShowSettings(true); pump(); mainframe.ShowSettings(false); pump(); }),
                new KeyValuePair<string, Action>("Mods page shown and back", delegate { mainframe.ShowMods(true); pump(); mainframe.ShowMods(false); pump(); }),
                new KeyValuePair<string, Action>("Mainframe hidden and shown", delegate { mainframe.Hide(); pump(); mainframe.Show(); pump(); }),
                new KeyValuePair<string, Action>("a line said and cleared", delegate { Say("A probe line " + turn++ + "."); pump(); Say(null); pump(); }),
            };
            try
            {
                foreach (KeyValuePair<string, Action> act in acts)
                {
                    try
                    {
                        for (int i = 0; i < 5; i++) act.Value();
                        LeakCensus before = TakeCensus();
                        Stopwatch took = Stopwatch.StartNew();
                        for (int i = 0; i < 60; i++) act.Value();
                        took.Stop();
                        report.Add(act.Key + " x60 (" + took.ElapsedMilliseconds + " ms): " + CensusChange(before, TakeCensus(), 60));
                    }
                    catch (Exception problem) { report.Add(act.Key + ": stopped, " + problem.Message); }
                }
                ToolSection = sectionWas;
                mainframe.FillTools();
                LeakCensus idleFrom = TakeCensus(), idleWas = idleFrom;
                for (int minute = 1; minute <= idleMinutes; minute++)
                {
                    Stopwatch waited = Stopwatch.StartNew();
                    while (waited.ElapsedMilliseconds < 60000) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                    LeakCensus idleNow = TakeCensus();
                    report.Add("idle minute " + minute + ": " + CensusChange(idleWas, idleNow, 1));
                    idleWas = idleNow;
                }
                if (idleMinutes > 0) report.Add("idle, " + idleMinutes + " minutes: " + CensusChange(idleFrom, idleWas, idleMinutes) + " (each = a minute)");
                report.Add("End: " + CensusSaid(idleWas));
            }
            finally
            {
                if (ToolSection != sectionWas) ToolSection = sectionWas;
                mainframe.ShowSettings(false);
                mainframe.ShowMods(false);
                mainframe.FillTools();
                if (!mainframeWas) mainframe.Hide();
                File.WriteAllLines(Path.Combine(output, "leak-probe.txt"), report.ToArray());
            }
            checks.Add("PROBE leaks: 60 repeats per action, " + sections.Count + " tool sections, " + idleMinutes + " idle minutes (leak-probe.txt)");
        }

        // A long run of her ordinary life, one row a minute in soak.csv: memory, managed memory (after a full collection
        // every tenth minute only, so her own collections show), Windows' objects. CAPRI_SOAK_MINUTES sets its length.
        private void ProbeSoak(List<string> checks, string output)
        {
            int minutes;
            if (!int.TryParse(Environment.GetEnvironmentVariable("CAPRI_SOAK_MINUTES") ?? "", out minutes) || minutes <= 0) minutes = 120;
            string file = Path.Combine(output, "soak.csv");
            File.WriteAllText(file, "minute,private_mb,working_mb,managed_mb,collected,user,gdi,handles,child_windows,clock_entries,gen2" + Environment.NewLine);
            Stopwatch run = Stopwatch.StartNew();
            for (int minute = 0; minute <= minutes; minute++)
            {
                while (run.ElapsedMilliseconds < minute * 60000L) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                bool collect = minute % 10 == 0;
                LeakCensus now = collect ? TakeCensus() : null;
                WindowUse use = now != null ? now.Use : WindowUse.Read();
                long managed = now != null ? now.Managed : GC.GetTotalMemory(false);
                File.AppendAllText(file, minute + "," + (use.Private >> 20) + "," + (use.Working >> 20) + "," + (managed >> 20) + "," + (collect ? 1 : 0) + "," + use.User + ","
                    + use.Gdi + "," + use.Handles + "," + (now != null ? now.Children.ToString() : "") + "," + (now != null ? now.Jobs.Length.ToString() : "") + "," + GC.CollectionCount(2) + Environment.NewLine);
            }
            checks.Add("PROBE soak: " + minutes + " minutes of her ordinary life, a row a minute (soak.csv)");
        }
        // Her background asks through her brain on this PC, then HD voice lines, one row each in asks.csv: what the
        // ask built, managed memory after a full collection and private memory, so kept memory splits from native.
        private void ProbeAsks(List<string> checks, string output)
        {
            int count, lines;
            if (!int.TryParse(Environment.GetEnvironmentVariable("CAPRI_PROBE_ASKS") ?? "", out count) || count <= 0) count = 100;
            if (!int.TryParse(Environment.GetEnvironmentVariable("CAPRI_PROBE_HD_LINES") ?? "", out lines) || lines < 0) lines = 0;
            string model = Environment.GetEnvironmentVariable("CAPRI_PROBE_MODEL") ?? "gemma4:e4b-it-qat";
            string voiceData = Environment.GetEnvironmentVariable("CAPRI_PROBE_VOICE_DATA");
            AppDomain.MonitoringIsEnabled = true;
            string[][] kinds =
            {
                new[] { "blend", "You write one short line in her voice, in the mood given. Reply with the line only.", "Mood: smug. Write one line for: they came back to the computer.", "3000" },
                new[] { "smooth", "Rewrite the line so it reads naturally, same meaning, same length. Reply with the line only.", "you was gone a long time and i are bored now", "200" },
                new[] { "translate", "Translate each numbered line into Spanish. Reply with only the same numbered lines.", "1. Settings\n2. Give gift\n3. Wake up\n4. Her brain is online.", "3000" },
                new[] { "away", "Read what they said about time they were away from their computer. Reply with one word: worked, slept, out, or unsure.", "had a nap after lunch", "8" },
            };
            string file = Path.Combine(output, "asks.csv");
            File.WriteAllText(file, "n,kind,ms,reply_chars,built_kb,managed_kb,managed_change_kb,private_mb,working_mb,handles,threads,clock_entries" + Environment.NewLine);
            Cloud remoteWas = brain.Remote;
            string modelWas = brain.Model;
            List<string> report = new List<string>();
            long[] first = null, last = null;
            Func<long[]> measure = delegate
            {
                for (int i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
                WindowUse use = WindowUse.Read();
                int threads;
                using (Process own = Process.GetCurrentProcess()) threads = own.Threads.Count;
                return new[] { GC.GetTotalMemory(true), use.Private, use.Working, use.Handles, threads, Clock.JobNames().Length };
            };
            Action<string, string, Func<string>> row = delegate(string n, string kind, Func<string> work)
            {
                long built = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
                Stopwatch took = Stopwatch.StartNew();
                string reply;
                try { reply = work() ?? ""; } catch (Exception problem) { reply = ""; report.Add(n + " " + kind + ": " + problem.Message); }
                took.Stop();
                built = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize - built;
                long[] now = measure();
                if (first == null) first = now;
                long change = last == null ? 0 : now[0] - last[0];
                last = now;
                File.AppendAllText(file, n + "," + kind + "," + took.ElapsedMilliseconds + "," + reply.Length + "," + (built >> 10) + "," + (now[0] >> 10) + "," + (change >> 10) + ","
                    + (now[1] >> 20) + "," + (now[2] >> 20) + "," + now[3] + "," + now[4] + "," + now[5] + Environment.NewLine);
            };
            // Off her window's thread, as her own background asks are, with her window kept answering.
            Action<Action> aside = delegate(Action work)
            {
                System.Threading.Thread worker = new System.Threading.Thread(delegate() { work(); }) { IsBackground = true };
                worker.Start();
                while (worker.IsAlive) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
            };
            try
            {
                brain.Remote = null;
                brain.Model = model;
                aside(delegate
                {
                    row("0", "start", delegate { return ""; });
                    for (int n = 1; n <= count; n++)
                    {
                        string[] kind = kinds[(n - 1) % kinds.Length];
                        row(n.ToString(), kind[0], delegate { return brain.Aside(kind[1], kind[2], int.Parse(kind[3])); });
                    }
                });
                report.Add(count + " asks through " + model + ": managed KB " + ((last[0] - first[0]) >> 10) + " (" + (((last[0] - first[0]) >> 10) / (double)count).ToString("0.0") + " each), private MB "
                    + ((last[1] - first[1]) >> 20) + ", handles " + (last[3] - first[3]) + ", threads " + (last[4] - first[4]));
                if (lines > 0 && voiceData != null)
                {
                    QwenVoice hd = new QwenVoice(voiceData) { Hardware = Machine.Read() };
                    long[] voiceFrom = null;
                    try
                    {
                        aside(delegate
                        {
                            row("hd0", "hd wake", delegate { hd.Warm(); return ""; });
                            voiceFrom = last;
                            for (int n = 1; n <= lines; n++) row("hd" + n, "hd line", delegate { return Voice.Seconds(hd.Speak("A probe line, number " + n + ", said to see what each one keeps.")).ToString("0.0"); });
                        });
                        report.Add(lines + " HD lines: managed KB " + ((last[0] - voiceFrom[0]) >> 10) + ", private MB " + ((last[1] - voiceFrom[1]) >> 20) + ", handles " + (last[3] - voiceFrom[3]) + ", threads " + (last[4] - voiceFrom[4]));
                    }
                    finally { hd.Stop(); }
                }
            }
            finally
            {
                brain.Remote = remoteWas;
                brain.Model = modelWas;
                File.WriteAllLines(Path.Combine(output, "asks-probe.txt"), report.ToArray());
            }
            checks.Add("PROBE asks: " + string.Join("; ", report.ToArray()) + " (asks.csv)");
        }
        // The models that load into her own process, each from CAPRI_PROBE_MODELS_DATA, used once, then unloaded:
        // private memory before, loaded and after, for models-probe.txt.
        private void ProbeModels(List<string> checks, string output)
        {
            string data = Environment.GetEnvironmentVariable("CAPRI_PROBE_MODELS_DATA");
            if (data == null) { checks.Add("LIMIT models probe: CAPRI_PROBE_MODELS_DATA names no seed"); return; }
            List<string> report = new List<string>();
            Func<long> held = delegate { for (int i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); } return WindowUse.Read().Private; };
            Action<string, Action, Action> step = delegate(string named, Action load, Action unload)
            {
                long before = held();
                Stopwatch took = Stopwatch.StartNew();
                try { load(); }
                catch (Exception problem) { report.Add(named + ": stopped, " + problem.Message); try { unload(); } catch (Exception) { } return; }
                took.Stop();
                long loaded = held();
                unload();
                long after = held();
                report.Add(named + ": +" + ((loaded - before) >> 20) + " MB private loaded (" + took.ElapsedMilliseconds + " ms), " + ((after - before) >> 20) + " MB left once unloaded");
            };
            report.Add("start: " + (held() >> 20) + " MB private");
            LocalVoice free = new LocalVoice(data);
            step("free voice, warmed and one line said", delegate { free.Warm(); free.Speak("A probe line, said to see what the free voice holds."); }, delegate { free.Dispose(); });
            LocalEars own = new LocalEars(data);
            step("her ears, warmed and three seconds heard", delegate { own.Warm(); own.Hear(new short[Ears.Rate * 3]); }, delegate { own.Dispose(); });
            WakeWord wake = new WakeWord(data);
            System.Reflection.MethodInfo open = typeof(WakeWord).GetMethod("Open", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            step("her wake word spotter", delegate { open.Invoke(wake, null); }, delegate { wake.Dispose(); });
            report.Add("end: " + (held() >> 20) + " MB private");
            File.WriteAllLines(Path.Combine(output, "models-probe.txt"), report.ToArray());
            checks.Add("PROBE models: " + string.Join("; ", report.ToArray()) + " (models-probe.txt)");
        }
        // Every collection she and her Mainframe hold, and every static one, counted by field: lists, sets, tables, queues,
        // arrays, built text. Items for collections, characters for text.
        private Dictionary<string, long> HeldCounts()
        {
            Dictionary<string, long> counts = new Dictionary<string, long>(StringComparer.Ordinal);
            System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            Action<string, object> count = delegate(string named, object value)
            {
                if (value == null) return;
                System.Collections.ICollection many = value as System.Collections.ICollection;
                if (many != null) { counts[named] = many.Count; return; }
                StringBuilder text = value as StringBuilder;
                if (text != null) { counts[named] = text.Length; return; }
                Type kind = value.GetType();
                System.Reflection.PropertyInfo size = kind.IsGenericType ? kind.GetProperty("Count") : null;
                if (size != null && size.PropertyType == typeof(int) && size.GetIndexParameters().Length == 0) counts[named] = (int)size.GetValue(value, null);
            };
            foreach (object owner in new object[] { this, mainframe })
                for (Type kind = owner.GetType(); kind != null && kind != typeof(Form) && kind != typeof(object); kind = kind.BaseType)
                    foreach (System.Reflection.FieldInfo field in kind.GetFields(all | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly))
                        try { count(kind.Name + "." + field.Name, field.GetValue(owner)); } catch (Exception) { }
            Type[] kinds;
            try { kinds = typeof(Companion).Assembly.GetTypes(); }
            catch (System.Reflection.ReflectionTypeLoadException partly) { kinds = partly.Types; }
            foreach (Type kind in kinds)
            {
                if (kind == null || kind.ContainsGenericParameters) continue;
                foreach (System.Reflection.FieldInfo field in kind.GetFields(all | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly))
                {
                    if (field.IsLiteral) continue;
                    try { count(kind.FullName.Replace("CapriDesktop.", "") + "." + field.Name, field.GetValue(null)); } catch (Exception) { }
                }
            }
            return counts;
        }

        // Her Mainframe drawn on demand, timed: opened from hidden, a page turned and back, a TOOLS section filled.
        private string MainframeTimes()
        {
            Func<Action, long> timed = delegate(Action work)
            {
                long best = long.MaxValue;
                for (int i = 0; i < 3; i++)
                {
                    Stopwatch took = Stopwatch.StartNew();
                    work();
                    mainframe.Refresh();
                    best = Math.Min(best, took.ElapsedMilliseconds);
                    Application.DoEvents();
                }
                return best;
            };
            long open = timed(delegate { mainframe.Hide(); Application.DoEvents(); mainframe.Show(); });
            long page = timed(delegate { mainframe.ShowSettings(true); mainframe.Refresh(); mainframe.ShowSettings(false); });
            long fill = timed(delegate { mainframe.FillTools(); });
            return "Mainframe open " + open + " ms, Settings and back " + page + " ms, TOOLS filled " + fill + " ms (best of 3)";
        }

        // What grows with time that is not memory, over CAPRI_GROWTH_MINUTES (default 8) of her idling: every
        // collection's count, her clock's entries and the Mainframe's draw times, at the start and the end.
        private void ProbeGrowth(List<string> checks, string output)
        {
            int minutes;
            if (!int.TryParse(Environment.GetEnvironmentVariable("CAPRI_GROWTH_MINUTES") ?? "", out minutes) || minutes <= 0) minutes = 8;
            bool mainframeWas = mainframe.Visible;
            if (!mainframe.Visible) mainframe.Show();
            List<string> report = new List<string>();
            string timesFrom = MainframeTimes();
            Dictionary<string, long> from = HeldCounts();
            string[] jobsFrom = Clock.JobNames();
            Stopwatch waited = Stopwatch.StartNew();
            while (waited.ElapsedMilliseconds < minutes * 60000L) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
            Dictionary<string, long> to = HeldCounts();
            string[] jobsTo = Clock.JobNames();
            report.Add("start: " + timesFrom);
            report.Add("after " + minutes + " minutes: " + MainframeTimes());
            report.Add("clock entries: " + jobsFrom.Length + " to " + jobsTo.Length);
            List<string> grew = new List<string>();
            foreach (KeyValuePair<string, long> one in to)
            {
                long was;
                if (!from.TryGetValue(one.Key, out was)) was = 0;
                if (one.Value > was) grew.Add(one.Key + " " + was + " to " + one.Value);
            }
            grew.Sort(StringComparer.Ordinal);
            report.Add(grew.Count + " of " + to.Count + " collections grew:");
            foreach (string one in grew) report.Add("  " + one);
            if (!mainframeWas) mainframe.Hide();
            File.WriteAllLines(Path.Combine(output, "growth-probe.txt"), report.ToArray());
            checks.Add("PROBE growth: " + minutes + " idle minutes, " + grew.Count + " collections grew (growth-probe.txt)");
        }
        [DllImport("dwmapi.dll", EntryPoint = "DwmFlush")] private static extern int ProbeFlush();

        // The Mainframe's paced drag against a bare frame wait, 150 steps each: DwmFlush alone, then her Paced step
        // with the Mainframe really moved, at its size and at half. On the checks' own desktop, which nobody sees.
        private void ProbeDragPace(List<string> checks, string output)
        {
            List<string> report = new List<string>();
            bool mainframeWas = mainframe.Visible;
            FormWindowState stateWas = mainframe.WindowState;
            if (!mainframe.Visible) mainframe.Show();
            if (stateWas == FormWindowState.Minimized) mainframe.WindowState = FormWindowState.Normal;
            Point placeWas = mainframe.Location;
            Size sizeWas = mainframe.Size;
            Func<List<double>, string> said = delegate(List<double> waits)
            {
                waits.Sort();
                double sum = 0;
                foreach (double one in waits) sum += one;
                return "mean " + (sum / waits.Count).ToString("0.0") + " ms, median " + waits[waits.Count / 2].ToString("0.0") + ", p95 " + waits[waits.Count * 95 / 100].ToString("0.0") + ", most " + waits[waits.Count - 1].ToString("0.0");
            };
            List<double> bare = new List<double>();
            int failed = 0;
            for (int i = 0; i < 150; i++)
            {
                Stopwatch took = Stopwatch.StartNew();
                if (ProbeFlush() != 0) failed++;
                bare.Add(took.Elapsed.TotalMilliseconds);
                Application.DoEvents();
            }
            report.Add("DwmFlush alone x150: " + said(bare) + (failed > 0 ? ", " + failed + " failed" : ""));
            Point middle = new Point(mainframe.Left + mainframe.Width / 2, mainframe.Top + mainframe.Height / 2);
            List<double> pumped = new List<double>();
            StringBuilder kinds = new StringBuilder();
            double refresh = 0;
            System.Threading.Thread pump = new System.Threading.Thread(delegate()
            {
                using (Mainframe.FramePace pace = new Mainframe.FramePace())
                {
                    pace.Begin(middle);
                    refresh = pace.Milliseconds;
                    for (int i = 0; i < 120; i++)
                    {
                        int clockWas = pace.ClockBeats;
                        Stopwatch took = Stopwatch.StartNew();
                        pace.Wait(middle);
                        pumped.Add(took.Elapsed.TotalMilliseconds);
                        kinds.Append(pace.ClockBeats > clockWas ? 'c' : 'f');
                    }
                }
            }) { IsBackground = true };
            pump.Start();
            while (pump.IsAlive) { Application.DoEvents(); System.Threading.Thread.Sleep(5); }
            report.Add("refresh period " + refresh.ToString("0.00") + " ms");
            report.Add("FramePace on a thread of its own x120: " + said(new List<double>(pumped)) + "; steps (f compositor, c clock) " + kinds);
            StringBuilder each = new StringBuilder();
            foreach (double one in pumped) each.Append(one.ToString("0.0")).Append(' ');
            report.Add("  each: " + each);
            IntPtr box = Marshal.AllocHGlobal(16);
            try
            {
                foreach (bool half in new[] { false, true })
                {
                    if (half) mainframe.Size = new Size(sizeWas.Width / 2, sizeWas.Height / 2);
                    Application.DoEvents();
                    Point from = mainframe.Location;
                    int step = 0;
                    Func<Point> mouse = delegate { return new Point(from.X + 100 + (step % 60) * 4, from.Y + 100 + (step % 60) * 2); };
                    List<double> paced = new List<double>();
                    Mainframe.FramePace frames = new Mainframe.FramePace();
                    frames.Begin(mouse());
                    DragSteps.Begin();
                    for (step = 0; step < 150; step++)
                    {
                        Marshal.WriteInt32(box, 0, mainframe.Left); Marshal.WriteInt32(box, 4, mainframe.Top);
                        Marshal.WriteInt32(box, 8, mainframe.Right); Marshal.WriteInt32(box, 12, mainframe.Bottom);
                        Message moving = Message.Create(mainframe.Handle, 0x0216, IntPtr.Zero, box);
                        Stopwatch took = Stopwatch.StartNew();
                        Mainframe.Paced(ref moving, mouse, new Point(100, 100), frames);
                        paced.Add(took.Elapsed.TotalMilliseconds);
                        mainframe.Location = new Point(Marshal.ReadInt32(box, 0), Marshal.ReadInt32(box, 4));
                        Application.DoEvents();
                        // A mouse reports about every 4 ms.
                        System.Threading.Thread.Sleep(4);
                    }
                    report.Add("Paced step and move x150, Mainframe " + mainframe.Width + "x" + mainframe.Height + ": " + said(paced) + "; her log's form: " + DragSteps.Said());
                }
            }
            finally
            {
                Marshal.FreeHGlobal(box);
                mainframe.Size = sizeWas;
                mainframe.Location = placeWas;
                mainframe.WindowState = stateWas;
                if (!mainframeWas) mainframe.Hide();
                File.WriteAllLines(Path.Combine(output, "drag-probe.txt"), report.ToArray());
            }
            checks.Add("PROBE drag pace: " + string.Join("; ", report.ToArray()));
        }
    }
}
#endif
