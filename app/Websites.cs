using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
#if !CROSS
using System.Windows.Automation;
using System.Runtime.InteropServices;
#endif

namespace DesktopNeon
{
    internal sealed class Websites
    {
        [DataContract]
        private sealed class Entry
        {
            [DataMember] internal string Name;
            [DataMember] internal string Address;
        }

        private readonly SavedList<Entry> file;
        private readonly object gate = new object();
        private readonly List<Entry> entries = new List<Entry>();
        #if CROSS
        internal Func<string> Current = delegate { return null; };
        internal Func<string> CurrentProblem = delegate { return null; };
#else
        internal Func<string> Current = FrontAddress;
#endif

        internal Websites(string folder)
        {
            file = new SavedList<Entry>(Path.Combine(folder, "websites.json"), "website nicknames");
            foreach (Entry item in file.Read(saved => !string.IsNullOrWhiteSpace(saved.Name) && Address(saved.Address) != null))
                entries.Add(new Entry { Name = Key(item.Name), Address = Address(item.Address) });
        }

        private static string Key(string name) { return Regex.Replace((name ?? "").Trim().Trim('"', '\'', '\u201c', '\u201d').Trim(), @"\s+", " ").ToLowerInvariant(); }

        internal string Find(string name)
        {
            string key = Key(name);
            lock (gate) foreach (Entry item in entries) if (item.Name == key) return item.Address;
            return null;
        }

        private static string Bare(string name) { return Key(Regex.Replace(Regex.Replace(Key(name), @"\s+(?:web\s?site|site)$", ""), @"^(?:my|the)\s+", "")); }

        // Her saved name wins first; "my school website" can then mean "school" (john_sandevistan).
        internal string Nickname(string name)
        {
            string key = Key(name);
            string withoutSite = Regex.Replace(key, @"\s+(?:web\s?site|site)$", "", RegexOptions.IgnoreCase);
            foreach (string candidate in new[] { key, withoutSite, Regex.Replace(key, @"^(?:my|the)\s+", ""), Regex.Replace(withoutSite, @"^(?:my|the)\s+", "") })
                if (Find(candidate) != null) return Key(candidate);
            string bare = Bare(key), named = null;
            lock (gate)
                foreach (Entry item in entries)
                    if (bare.Length > 0 && Bare(item.Name) == bare)
                    {
                        if (named != null && named != item.Name) return null;
                        named = item.Name;
                    }
            return named;
        }

        internal static int Distance(string a, string b)
        {
            int[] row = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) row[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                int corner = row[0];
                row[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int up = row[j];
                    row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), corner + (a[i - 1] == b[j - 1] ? 0 : 1));
                    corner = up;
                }
            }
            return row[b.Length];
        }

        internal static string Address(string text)
        {
            string value = (text ?? "").Trim();
            if (Regex.IsMatch(value, @"\s")) return null;
            if (!Regex.IsMatch(value, @"^[a-z][a-z0-9+.-]*://", RegexOptions.IgnoreCase)) value = "https://" + value;
            Uri uri;
            return Uri.TryCreate(value, UriKind.Absolute, out uri) && (uri.Scheme == "https" || uri.Scheme == "http") && uri.Host.Length > 0 && uri.UserInfo.Length == 0 && (uri.Host.Contains(".") || uri.Host == "localhost") ? uri.AbsoluteUri : null;
        }

        internal string Do(ToolArguments args) { return file.Told(Reply(args)); }

        private string Reply(ToolArguments args)
        {
            string name = Key(args.Name);
            if (args.Action == "forget") name = Nickname(name) ?? name;
            string address = args.Action == "list" || args.Action == "forget" ? null : Address(string.IsNullOrWhiteSpace(args.Site) ? Current() : args.Site);
#if CROSS
            if (args.Action != "list" && args.Action != "forget" && address == null && string.IsNullOrWhiteSpace(args.Site))
            {
                string problem = CurrentProblem();
                if (problem != null) return problem;
            }
#endif
            lock (gate)
            {
                if (args.Action == "list")
                {
                    List<string> lines = new List<string>();
                    foreach (Entry item in entries) lines.Add(item.Name + ": " + item.Address);
                    return lines.Count == 0 ? "You haven't given me any website nicknames yet." : "Your websites:\n" + string.Join("\n", lines.ToArray());
                }
                if (name.Length == 0) return "What should I call that website?";
                if (args.Action != "forget" && address == null) return "I couldn't read that browser's address. Tell me: remember " + name + " is example.com/page, with its address.";
                List<Entry> next = new List<Entry>(entries);
                int removed = next.RemoveAll(item => item.Name == name);
                if (args.Action == "forget" && removed == 0) return "I don't have a website called " + name + ".";
                if (args.Action != "forget") next.Add(new Entry { Name = name, Address = address });
                try
                {
                    file.Write(next, ".tmp");
                    entries.Clear(); entries.AddRange(next);
                }
                catch (IOException) { return "Couldn't save your website nicknames just now."; }
                catch (UnauthorizedAccessException) { return "Couldn't save your website nicknames just now."; }
                return args.Action == "forget" ? "Forgot the " + name + " website." : "I'll remember " + name + " as " + address;
            }
        }

        internal static ToolArguments Request(string text)
        {
            if (Regex.IsMatch(text, @"^(?:what websites do you know|list (?:my |the )?websites|show (?:me )?(?:my |the )?websites)$", RegexOptions.IgnoreCase)) return new ToolArguments { Action = "list" };
            Match current = Regex.Match(text, @"^(?:remember (?:this|the) (?:web)?site(?: that i(?:'m| am) (?:currently )?on)? as|call (?:this|the) (?:web)?site)\s+(.+)$", RegexOptions.IgnoreCase);
            if (current.Success) return new ToolArguments { Action = "save", Name = Key(current.Groups[1].Value) };
            Match explicitSite = Regex.Match(text, @"^remember\s+(.+?)\s+(?:is|as)\s+(\S+)$", RegexOptions.IgnoreCase);
            // "Remember my score is 12.5" is a note about them, so an address has to look like one.
            if (explicitSite.Success && Regex.IsMatch(explicitSite.Groups[2].Value, @"[a-z]{2}(?:[/:?#]\S*)?$|^(?:https?://)?\d+\.\d+\.\d+\.\d+", RegexOptions.IgnoreCase) && Address(explicitSite.Groups[2].Value) != null) return new ToolArguments { Action = "save", Name = Key(explicitSite.Groups[1].Value), Site = Address(explicitSite.Groups[2].Value) };
            Match addressFirst = Regex.Match(text, @"^remember\s+(\S+)\s+as\s+(.+?)(?:\s+(?:and open it (?:the )?next time i say|so i can just say)\s+(.+))?$", RegexOptions.IgnoreCase);
            if (addressFirst.Success && Regex.IsMatch(addressFirst.Groups[1].Value, @"[a-z]{2}(?:[/:?#]\S*)?$|^(?:https?://)?\d+\.\d+\.\d+\.\d+", RegexOptions.IgnoreCase) && Address(addressFirst.Groups[1].Value) != null)
            {
                string name = Key(addressFirst.Groups[2].Value);
                if (addressFirst.Groups[3].Success && Key(addressFirst.Groups[3].Value) != name) return null;
                return new ToolArguments { Action = "save", Name = name, Site = Address(addressFirst.Groups[1].Value) };
            }
            Match forgotten = Regex.Match(text, @"^forget (?:the )?(.+?) (?:web)?site$", RegexOptions.IgnoreCase);
            return forgotten.Success ? new ToolArguments { Action = "forget", Name = Key(forgotten.Groups[1].Value) } : null;
        }

        internal static bool Browser(string program) { return Regex.IsMatch(program ?? "", @"^(?:chrome|msedge|firefox|opera|opera gx|brave|vivaldi)$", RegexOptions.IgnoreCase); }

        internal static IntPtr BrowserWindow(IntPtr front, string program, bool hers, IList<OpenWindow> windows)
        {
            if (Browser(program)) return front;
            if (hers) foreach (OpenWindow window in windows) if (Browser(window.Program)) return window.Handle;
            return IntPtr.Zero;
        }

        internal static int AddressScore(string id, string name, bool document)
        {
            if (document) return 0;
            if (Regex.IsMatch(id ?? "", @"^(?:urlbar(?:-input)?|address(?:Edit|Field|_field)?|omnibox)$", RegexOptions.IgnoreCase)) return 3;
            return Regex.IsMatch(name ?? "", @"address|search or enter|search with.*enter|adresse|direcci[oó]n|indirizzo|endere[cç]o", RegexOptions.IgnoreCase) ? 2 : 0;
        }

#if !CROSS
        internal static string FrontAddress()
        {
            try
            {
                IntPtr front = Hands.Foreground();
                if (front == IntPtr.Zero) return null;
                AutomationElement window = AutomationElement.FromHandle(front);
                using (Process process = Process.GetProcessById(window.Current.ProcessId))
                using (Process own = Process.GetCurrentProcess())
                    front = BrowserWindow(front, process.ProcessName, process.Id == own.Id, process.Id == own.Id ? Hands.Windows() : new List<OpenWindow>());
                return front == IntPtr.Zero ? null : WindowAddress(front);
            }
            catch (Exception) { return null; }
        }

        // Record the attempt before calling UI Automation. It can throw after a control receives input.
        internal enum SearchStep { None, Inspect, Edit, Submit }

        internal static string SearchStop(SearchStep step, bool recap = false)
        {
            switch (step)
            {
                case SearchStep.Inspect:
                    return recap ? "I couldn't verify the next step. I left the search box alone. I'd check the active tab first." :
                        "I stopped before editing the search box.";
                case SearchStep.Edit:
                    return recap ? "The search box may have changed, but I didn't press Search. I'd check the text before continuing." :
                        "I tried to edit the search box. I didn't press Search.";
                case SearchStep.Submit:
                    return recap ? "I tried to submit it once. The results are unconfirmed, so I'd check the page before trying again." :
                        "I tried to submit the search. I couldn't verify the results.";
                default:
                    return "I couldn't verify the change in that tab. I stopped without repeating it.";
            }
        }

        internal enum TabUse { Launch, AlreadyOpen, Ask, Stopped, Changed, Uncertain }
        internal static TabUse InspectTab(string address, bool searching, string browser, bool fresh,
            Func<bool> current, Func<IntPtr> front, Func<string> program, Func<IntPtr, View> read,
            Func<View, TabUse> changeSearch = null, SelectionSource expected = null)
        {
            // A relative request must never fall back to a launch after
            // losing the tab it refers to, even for an explicit new tab.
            if (expected == null && (fresh || current == null)) return TabUse.Launch;
            if (current == null) return TabUse.Stopped;
            if (!current()) return TabUse.Stopped;
            IntPtr window = front();
            string app = program();
            if (window == IntPtr.Zero || string.IsNullOrEmpty(browser) || !Browser(app) ||
                !string.Equals(Hands.BrowserProgram(browser), app, StringComparison.OrdinalIgnoreCase))
                return expected == null ? TabUse.Launch : TabUse.Stopped;
            // Opera and Opera GX can share a process name.
            if (string.Equals(app, "opera", StringComparison.OrdinalIgnoreCase))
                return expected == null ? TabUse.Ask : TabUse.Stopped;
            if (front() != window || !current()) return TabUse.Stopped;
            View page = read(window);
            if (front() != window || program() != app || !current()) return TabUse.Stopped;
            if (expected != null && !expected.Matches(SkillsPaths.Data, SimTime.UtcNow, window, page))
                return TabUse.Stopped;
            Uri wanted, active;
            if (page == null || page.Window != window || !Uri.TryCreate(address, UriKind.Absolute, out wanted) ||
                !Uri.TryCreate(page.Address, UriKind.Absolute, out active)) return TabUse.Ask;
            if (wanted.Scheme != active.Scheme || wanted.IdnHost != active.IdnHost || wanted.Port != active.Port)
                return expected == null ? TabUse.Launch : TabUse.Stopped;
            if (fresh) return TabUse.Launch;
            if (wanted.UserInfo.Length != 0 || active.UserInfo.Length != 0) return TabUse.Ask;
            // Any page on the requested site can satisfy a visit. A specific
            // resource or search requires the whole URL including the query.
            if (wanted.AbsoluteUri == active.AbsoluteUri ||
                !searching && wanted.PathAndQuery == "/" && wanted.Fragment.Length == 0)
                return TabUse.AlreadyOpen;
            return searching && changeSearch != null ? changeSearch(page) : TabUse.Ask;
        }

        // Only a matched search page can support a second search. The text
        // currently in the field must still explain the displayed address.
        internal static bool SearchMatches(string site, string value, string address)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 180 || value.Trim() != value ||
                string.IsNullOrEmpty(address) || Regex.IsMatch(value, @"[\p{C}]")) return false;
            string expected = Hands.ResumeAddress(site, value);
            if (expected == null) return false;
            if (expected == address) return true;
            // HTML form queries encode spaces as '+'. Only convert spaces
            // in the final query value. A literal plus stays escaped as %2B.
            string prefix = Hands.SearchPrefix(site);
            return FormQuery(prefix) && expected.StartsWith(prefix, StringComparison.Ordinal) &&
                prefix + expected.Substring(prefix.Length).Replace("%20", "+") == address;
        }

        private static bool FormQuery(string prefix)
        {
            return prefix != null && prefix.IndexOf('?') >= 0 && prefix.EndsWith("=", StringComparison.Ordinal);
        }

        // The managed reader exposes a display description. A generic group
        // can use the same description as a search form. Read the actual
        // landmark and role for this group inside the selected browser only.
        private static class SearchGroup
        {
            private const int Descendants = 4, RuntimeId = 30000, AriaRole = 30101, LandmarkType = 30157;

            internal static string Read(IntPtr window, AutomationElement group, string label)
            {
                var id = group.GetRuntimeId();
                if (id == null || id.Length == 0) return null;
                ISearchAutomation client = null;
                ISearchCondition condition = null;
                ISearchElement root = null, match = null;
                try
                {
                    client = (ISearchAutomation)Activator.CreateInstance(Type.GetTypeFromCLSID(
                        new Guid("ff48dba4-60ef-4201-aa87-54103eef594e")));
                    root = client.ElementFromHandle(window);
                    condition = client.CreatePropertyCondition(RuntimeId, id);
                    match = root.FindFirst(Descendants, condition);
                    if (match == null) return null;
                    object kind = match.GetCurrentPropertyValue(LandmarkType);
                    string role = match.GetCurrentPropertyValue(AriaRole) as string;
                    return kind is int ? SearchExample.GroupKey(id, group.Current.ControlType.Id, (int)kind, role, label) : null;
                }
                finally
                {
                    Release(match);
                    Release(condition);
                    Release(root);
                    Release(client);
                }
            }

            private static void Release(object value)
            {
                if (value != null) Marshal.ReleaseComObject(value);
            }

            // UIAutomationClient.h order. Only the three lookup methods and
            // the property reader are called. The other slots keep their positions.
            [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            private interface ISearchAutomation
            {
                void CompareElements();
                void CompareRuntimeIds();
                void GetRootElement();
                ISearchElement ElementFromHandle(IntPtr window);
                void ElementFromPoint();
                void GetFocusedElement();
                void GetRootElementBuildCache();
                void ElementFromHandleBuildCache();
                void ElementFromPointBuildCache();
                void GetFocusedElementBuildCache();
                void CreateTreeWalker();
                void ControlViewWalker();
                void ContentViewWalker();
                void RawViewWalker();
                void RawViewCondition();
                void ControlViewCondition();
                void ContentViewCondition();
                void CreateCacheRequest();
                void CreateTrueCondition();
                void CreateFalseCondition();
                ISearchCondition CreatePropertyCondition(int property, [MarshalAs(UnmanagedType.Struct)] object value);
            }

            [ComImport, Guid("352ffba8-0973-437c-a61f-f64cafd81df9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            private interface ISearchCondition { }

            [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            private interface ISearchElement
            {
                void SetFocus();
                void GetRuntimeId();
                ISearchElement FindFirst(int scope, ISearchCondition condition);
                void FindAll();
                void FindFirstBuildCache();
                void FindAllBuildCache();
                void BuildUpdatedCache();
                [return: MarshalAs(UnmanagedType.Struct)]
                object GetCurrentPropertyValue(int property);
            }
        }

        private sealed class SearchControls
        {
            internal AutomationElement Field, Button;
            internal ValuePattern Editor;
            internal InvokePattern Submit;

            internal string Value;
            private bool example;
            private IntPtr browser;
            private string fieldName, groupId;
            internal string FieldKey
            {
                get
                {
                    string id = Computer.FieldId(Field);
                    return string.IsNullOrEmpty(id) || !example ? id : id + "/" + groupId + "/" + fieldName;
                }
            }

            private static bool SearchButton(string name)
            {
                return string.Equals(name, "Search", StringComparison.OrdinalIgnoreCase);
            }

            private bool SameGroup()
            {
                if (!example) return true;
                var tree = TreeWalker.ControlViewWalker;
                var group = tree.GetParent(Field);
                return group != null && Automation.Compare(group, tree.GetParent(Button)) &&
                    Field.Current.Name == fieldName && SearchGroup.Read(browser, group, fieldName) == groupId;
            }

            internal bool Owns(IntPtr window, AutomationElement control)
            {
                var bounds = control.Current.BoundingRectangle;
                if (bounds.IsEmpty || bounds.Width < 3 || bounds.Height < 3) return false;
                var point = new System.Drawing.Point((int)(bounds.Left + bounds.Width / 2), (int)(bounds.Top + bounds.Height / 2));
                return Computer.ControlAt(window, Computer.FieldId(control), point);
            }

            internal bool Ready(string expected, SearchControls edited)
            {
                return Editor.Current.Value == expected && !Editor.Current.IsReadOnly && !Field.Current.IsPassword &&
                    Field.Current.IsEnabled && Button.Current.IsEnabled && !Field.Current.IsOffscreen &&
                    !Button.Current.IsOffscreen && !Button.Current.HasKeyboardFocus &&
                    (!Field.Current.HasKeyboardFocus || edited != null && edited.Same(this)) &&
                    SearchButton(Button.Current.Name) && SameGroup();
            }

            internal bool Same(SearchControls other)
            {
                return other != null && example == other.example && fieldName == other.fieldName && groupId == other.groupId &&
                    Automation.Compare(Field, other.Field) && Automation.Compare(Button, other.Button);
            }

            // A page with another editable field might have unfinished work.
            // Never read its contents. Restrict the action to one search group.
            internal static SearchControls Read(IntPtr window, string expected, SearchControls edited = null)
            {
                return ReadPair(window, expected, edited, false);
            }

            internal static SearchControls ReadExample(IntPtr window, string expected)
            {
                return ReadPair(window, expected, null, true);
            }

            internal SearchControls Again(IntPtr window, string expected, SearchControls edited = null)
            {
                return ReadPair(window, expected, edited, example);
            }

            private static SearchControls ReadPair(IntPtr window, string expected, SearchControls edited, bool example)
            {
                // This worker only reads. A late return cannot issue input.
                SearchControls result = null;
                var reader = new System.Threading.Thread(delegate()
                {
                    try { result = Observe(window, expected, edited, example); }
                    catch (Exception) { result = null; }
                }) { IsBackground = true };
                reader.Start();
                return reader.Join(1500) ? result : null;
            }

            private static SearchControls Observe(IntPtr window, string expected, SearchControls edited, bool example)
            {
                var root = AutomationElement.FromHandle(window);
                var elements = root.FindAll(TreeScope.Descendants, new OrCondition(
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ComboBox),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.CheckBox),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.RadioButton),
                    new PropertyCondition(AutomationElement.IsValuePatternAvailableProperty, true)));
                if (elements.Count > 256) return null;
                var pair = new SearchControls();
                AutomationElement page = null;
                foreach (AutomationElement element in elements)
                {
                    var current = element.Current;
                    bool button = current.ControlType == ControlType.Button;
                    if (button && !SearchButton(current.Name) &&
                        !(bool)element.GetCurrentPropertyValue(AutomationElement.IsValuePatternAvailableProperty)) continue;
                    if (current.ControlType == ControlType.Document)
                    {
                        if (page != null || current.IsOffscreen || current.IsPassword) return null;
                        page = element;
                        continue;
                    }
                    bool? outside = Computer.OutsideDocument(element, root, 32);
                    if (!outside.HasValue) return null;
                    if (outside.Value) continue;
                    if (current.ControlType != ControlType.Edit && !button)
                    {
                        if (current.ControlType == ControlType.ComboBox || current.ControlType == ControlType.RadioButton ||
                            current.ControlType == ControlType.CheckBox || current.IsPassword) return null;
                        object value;
                        if (!element.TryGetCurrentPattern(ValuePattern.Pattern, out value) ||
                            !((ValuePattern)value).Current.IsReadOnly) return null;
                        continue;
                    }
                    // Chromium can focus the field when SetValue succeeds. Only
                    // accept that same field during the guarded post-edit read.
                    if (current.IsOffscreen || !current.IsEnabled || current.IsPassword ||
                        current.HasKeyboardFocus && (button || edited == null || !Automation.Compare(edited.Field, element)) ||
                        (button || !example) && !SearchButton(current.Name)) return null;
                    if (button)
                    {
                        if (pair.Button != null) return null;
                        pair.Button = element;
                    }
                    else
                    {
                        if (pair.Field != null) return null;
                        pair.Field = element;
                    }
                }
                if (page == null || pair.Field == null || pair.Button == null) return null;
                var tree = TreeWalker.ControlViewWalker;
                var group = tree.GetParent(pair.Field);
                if (group == null || Automation.Compare(group, page) || !Automation.Compare(group, tree.GetParent(pair.Button))) return null;
                if (example)
                {
                    pair.example = true;
                    pair.fieldName = pair.Field.Current.Name;
                    pair.browser = window;
                    pair.groupId = SearchGroup.Read(window, group, pair.fieldName);
                    if (pair.groupId == null) return null;
                }
                object editor, submit;
                if (!pair.Field.TryGetCurrentPattern(ValuePattern.Pattern, out editor) ||
                    !pair.Button.TryGetCurrentPattern(InvokePattern.Pattern, out submit)) return null;
                pair.Editor = (ValuePattern)editor;
                pair.Submit = (InvokePattern)submit;
                if (pair.Editor.Current.IsReadOnly) return null;
                pair.Value = pair.Editor.Current.Value;
                if (expected != null && pair.Value != expected) return null;
                return example && !pair.Ready(expected, edited) ? null : pair;
            }
        }

        // Never assume the search field is empty. Compare the current term
        // with the requested site's catalogue URL before replacing any text.
        private static SearchControls FindSearch(View page, string site)
        {
            string prefix = Hands.SearchPrefix(site);
            if (prefix == null || !page.Address.StartsWith(prefix, StringComparison.Ordinal)) return null;
            string term = page.Address.Substring(prefix.Length);
            string old = Uri.UnescapeDataString(FormQuery(prefix) ? term.Replace("+", " ") : term);
            return SearchMatches(site, old, page.Address) ? SearchControls.Read(page.Window, old) : null;
        }

        private static uint? LastInput()
        {
            uint sampled;
            long idle = Native.IdleMilliseconds(out sampled);
            return idle <= 0 ? (uint?)null : unchecked(sampled - (uint)idle);
        }

        // The caller owns the page, the permission checks and the controls.
        // After the first possible side effect no failure authorizes fallback.
        internal static TabUse SubmitSearch(Func<bool> current, Func<bool> editable, Action edit,
            Func<bool> ready, Action submit, Func<bool> observed, ref SearchStep step)
        {
            step = SearchStep.Inspect;
            try
            {
                if (!current() || !editable() || !current()) return TabUse.Stopped;
                step = SearchStep.Edit;
                edit();
                if (!current() || !ready() || !current()) return TabUse.Uncertain;
                step = SearchStep.Submit;
                submit();
                return current() && observed() && current() ? TabUse.Changed : TabUse.Uncertain;
            }
            catch (Exception) { return step == SearchStep.Inspect ? TabUse.Stopped : TabUse.Uncertain; }
        }

        // The isolated browser diagnostic also calls this entry point.
        internal static TabUse ChangeSearch(View page, string site, string words, string address, Func<bool> allowed)
        {
            SearchStep step = SearchStep.Inspect;
            return TryChangeSearch(page, site, words, address, allowed, ref step);
        }

        internal static TabUse TryChangeSearch(View page, string site, string words, string address, Func<bool> allowed,
            ref SearchStep step)
        {
            if (allowed == null || !SearchMatches(site, words, address)) return TabUse.Ask;
            return ChangeVisible(page, words, allowed, () => FindSearch(page, site),
                url => SearchMatches(site, words, url), ref step);
        }

        private static TabUse ChangeVisible(View page, string words, Func<bool> allowed, Func<SearchControls> find,
            Func<string, bool> matches, ref SearchStep step)
        {
            bool attempted = false;
            try
            {
                var input = LastInput();
                if (!input.HasValue) return TabUse.Stopped;
                var cursor = Computer.CursorAt();
                var watch = Stopwatch.StartNew();
                Func<bool> current = () => watch.ElapsedMilliseconds < 6000 && allowed() &&
                    !Computer.Interrupted && !Computer.Escape() && Computer.CursorAt() == cursor &&
                    !SysLines.Skipped(Computer.FrontProgram(), Computer.FrontTitle()) &&
                    Hands.Foreground() == page.Window && LastInput() == input;
                Func<bool> same = () => current() && page.SamePage(View.Read(page.Window)) && current();
                if (!same()) return TabUse.Stopped;
                var original = find();
                if (original == null) return TabUse.Ask;
                using (InControl.Hold())
                {
                    if (!same()) return TabUse.Stopped;
                    var field = original.Again(page.Window, original.Value);
                    if (!original.Same(field) || !field.Owns(page.Window, field.Field) ||
                        !field.Owns(page.Window, field.Button)) return TabUse.Ask;
                    SearchControls button = null;
                    // Operate on these UIA objects only. No global Enter key,
                    // clipboard or cursor movement. Check for takeover between steps.
                    attempted = true;
                    return SubmitSearch(current,
                        () => same() && field.Ready(original.Value, null),
                        () => field.Editor.SetValue(words),
                        delegate {
                            if (!same()) return false;
                            button = original.Again(page.Window, words, field);
                            return original.Same(button) && button.Owns(page.Window, button.Button) &&
                                same() && button.Ready(words, field);
                        },
                        () => button.Submit.Invoke(),
                        delegate {
                            while (current())
                            {
                                var after = View.Read(page.Window);
                                if (after == null || after.Tab != page.Tab || !current()) return false;
                                if (matches(after.Address))
                                    return after.SamePage(View.Read(page.Window)) && current();
                                if (after.Address != page.Address) return false;
                                System.Threading.Thread.Sleep(80);
                            }
                            return false;
                        }, ref step);
                }
            }
            catch (Exception) { return attempted ? TabUse.Uncertain : TabUse.Ask; }
        }

        // One user-led demonstration. Never construct a navigation target
        // from a page. Use its query shape only to compare observations.
        internal sealed class SearchExample
        {
            internal const string Invite = "Please do a test search in this tab, then tell me 'I searched for' and the words. I'll check the result first.";
            internal const string Confirm = "The search box and page address match your example. Should I run your original search once in this tab?";
            internal const string Complete = "The search box and page address match your request.";
            internal const string Offer = Complete + " Would you like a paused search card to review in Apps and sites?";
            internal const string Stop = "I couldn't verify that search here. I left the page alone.";
            internal readonly SelectionSource Start;
            internal readonly string Goal;
            private SelectionSource demonstrated;
            private string fieldId, buttonId;
            private int observed, spent;
            private readonly int revision = SiteLessons.Revision;
            private readonly SiteLessons.Entry saved;
            internal SiteLessons.Entry Draft { get; private set; }

            internal SearchExample(SelectionSource start, string goal, SiteLessons.Entry card = null)
            {
                Start = start;
                Goal = goal;
                saved = card;
            }

            private bool Reviewed()
            {
                bool exists;
                var item = SiteLessons.SearchMethod(Start.SearchHost, out exists);
                return saved == null ? !exists : item != null && item.Graph() == saved.Graph();
            }

            // Keep the role in the current task even for an exact label.
            // An in-place role change must invalidate the earlier observation.
            internal static string GroupKey(int[] id, int type, int kind, string role, string label)
            {
                const int SearchLandmark = 80004;
                if (id == null || id.Length == 0 || string.IsNullOrEmpty(role) || role.Length > 64 || role.Contains("/")) return null;
                bool search = type == ControlType.Group.Id && kind == SearchLandmark && role == "search";
                if (!FieldLabel(label, search)) return null;
                return string.Join(".", id) + "/" + type + "/" + kind + "/" + role;
            }

            // A descriptive label needs independent evidence from the parent
            // search landmark. Keep the submit button exact in both cases.
            internal static bool FieldLabel(string label, bool landmark)
            {
                if (string.Equals(label, "Search", StringComparison.OrdinalIgnoreCase)) return true;
                return landmark && SafeWords(label) && label.Length <= 60 &&
                    Regex.IsMatch(label, @"\ASearch(?: [\p{L}\d][\p{L}\d'-]*){1,6}\z", RegexOptions.IgnoreCase) &&
                    !Computer.SensitiveShortcut(label) &&
                    !Regex.IsMatch(label, @"\b(and|then|or|submit|share|save|draft|message|compose)\b", RegexOptions.IgnoreCase);
            }

            internal static bool SafeWords(string words)
            {
                return !string.IsNullOrWhiteSpace(words) && words.Length <= 120 && words == words.Trim() &&
                    !Regex.IsMatch(words, @"[\p{C}\\/@:]|\b(?:passwords?|passcodes?|secrets?|tokens?|credentials?)\b",
                        RegexOptions.IgnoreCase);
            }

            // One form parameter only. Never learn a redirect, fragment,
            // embedded credentials, other fields, or a partial match.
            internal static string Form(string url, string words)
            {
                Uri uri;
                if (!SafeWords(words) || !Uri.TryCreate(url, UriKind.Absolute, out uri) ||
                    uri.Scheme != "https" || uri.UserInfo.Length != 0 || uri.Fragment.Length != 0 ||
                    uri.AbsoluteUri != url || !Regex.IsMatch(uri.Query, @"^\?[a-zA-Z][a-zA-Z0-9_-]{0,39}=[^&;=]+$")) return null;
                string value = Uri.EscapeDataString(words);
                int start = url.IndexOf('=', url.IndexOf('?')) + 1;
                string encoded = url.Substring(start);
                return encoded == value || encoded == value.Replace("%20", "+") ? url.Substring(0, start) : null;
            }

            internal bool Current()
            {
                return revision == SiteLessons.Revision && SiteLessons.Private &&
                    Start.CurrentSwitch(SkillsPaths.Data, SimTime.UtcNow) && SafeWords(Goal) &&
                    Security.On(Security.Mouse) && !LearnFromMe.Running;
            }

            private static string[] Controls(View page, string words)
            {
                var pair = SearchControls.ReadExample(page.Window, words);
                if (pair == null || !pair.Owns(page.Window, pair.Field) || !pair.Owns(page.Window, pair.Button)) return null;
                return new[] { pair.FieldKey, Computer.FieldId(pair.Button) };
            }

            internal bool Check(View page, string words, Func<bool> current, Func<View> read,
                Func<View, string, string[]> controls)
            {
                if (System.Threading.Interlocked.Exchange(ref observed, 1) != 0 || !current() || !Current() ||
                    page == null || !Start.SameSwitchTab(page.Window, page) || Form(page.Address, words) == null)
                    return false;
                var ids = controls(page, words);
                if (ids == null || ids.Length != 2 || string.IsNullOrEmpty(ids[0]) || string.IsNullOrEmpty(ids[1]) ||
                    ids[0] == ids[1] || !current() || !page.SamePage(read()) || !current() || !Current()) return false;
                fieldId = ids[0];
                buttonId = ids[1];
                demonstrated = new SelectionSource(SkillsPaths.Data, SimTime.UtcNow, page.Window, page, Start.Browser);
                return true;
            }

            internal bool Accept(View page, string field, string button)
            {
                return demonstrated != null && Current() && field == fieldId && button == buttonId && page != null &&
                    demonstrated.Matches(SkillsPaths.Data, SimTime.UtcNow, page.Window, page);
            }

            internal string Run(ToolArguments args)
            {
                IntPtr window = Hands.Foreground();
                string program = Hands.BrowserProgram(Start.Browser);
                Func<bool> current = () => window != IntPtr.Zero && program != "opera" && Current() &&
                    args.CheckSearchTab != null && args.CheckSearchTab() && args.ResumeAllowed != null && args.ResumeAllowed() &&
                    args.PrivateSearchAllowed != null && args.PrivateSearchAllowed() && !args.NewSearchTab &&
                    string.Equals(Computer.FrontProgram(), program, StringComparison.OrdinalIgnoreCase) && Hands.Foreground() == window &&
                    !SysLines.Skipped(program, Computer.FrontTitle());
                return Follow(args, window, current, () => View.Read(window), Controls, Apply);
            }

            private TabUse Apply(ToolArguments args, View page, string original, Func<bool> current, Func<string, bool> matches)
            {
                return ChangeVisible(page, Goal, current, delegate {
                    var pair = SearchControls.ReadExample(page.Window, original);
                    return pair != null && Accept(page, pair.FieldKey, Computer.FieldId(pair.Button)) ? pair : null;
                }, matches, ref args.SearchInput);
            }

            internal string Follow(ToolArguments args, IntPtr window, Func<bool> current, Func<View> read,
                Func<View, string, string[]> controls,
                Func<ToolArguments, View, string, Func<bool>, Func<string, bool>, TabUse> apply)
            {
                if (!current() || !Current() || !Reviewed()) return Stop;
                View page = read();
                if (!current() || !Start.SameSwitchTab(window, page)) return Stop;
                bool teaching = args.ExampleWords != null;
                if (saved != null)
                {
                    // A reviewed card supplies the query key only. Rediscover
                    // the current controls and verify the already visible value.
                    if (teaching || !args.ChangeSearchHere || !Start.Matches(SkillsPaths.Data, SimTime.UtcNow, window, page))
                        return Stop;
                    string query = new Uri(page.Address).Query;
                    string key = "?" + saved.QueryKey + "=";
                    if (!query.StartsWith(key, StringComparison.Ordinal)) return Stop;
                    string value = Uri.UnescapeDataString(query.Substring(key.Length).Replace("+", " "));
                    if (!Check(page, value, current, read, controls)) return Stop;
                    teaching = value == Goal;
                }
                if (teaching && saved == null)
                {
                    if (!Check(page, args.ExampleWords, current, read, controls)) return Stop;
                    if (args.ExampleWords != Goal) return Confirm;
                }
                if (!teaching)
                {
                    if (System.Threading.Interlocked.Exchange(ref spent, 1) != 0 ||
                        !args.ChangeSearchHere || args.Search != Goal || !Accept(page, fieldId, buttonId)) return Stop;
                    string original = Uri.UnescapeDataString(page.Address.Substring(
                        page.Address.IndexOf('=', page.Address.IndexOf('?')) + 1).Replace("+", " "));
                    string prefix = Form(page.Address, original);
                    if (prefix == null || !current()) return Stop;
                    Func<string, bool> matches = url => Form(url, Goal) == prefix;
                    args.SearchInput = SearchStep.Inspect;
                    var use = apply(args, page, original, () => current() && Current() && Reviewed(), matches);
                    if (use == TabUse.Uncertain) return args.UnverifiedSearch();
                    if (use != TabUse.Changed) return Stop;
                    page = read();
                    if (!current() || !Start.SameSwitchTab(window, page) || !matches(page.Address))
                        return args.UnverifiedSearch();
                    var final = controls(page, Goal);
                    if (final == null || final.Length != 2 || string.IsNullOrEmpty(final[0]) ||
                        string.IsNullOrEmpty(final[1]) || final[0] == final[1] ||
                        !current() || !page.SamePage(read()) || !current()) return args.UnverifiedSearch();
                }
                if (!Current() || !current() || !Reviewed()) return args.UnverifiedSearch();
                args.SearchWindow = window;
                args.SearchTab = page.Tab;
                args.OpenedPage = new Uri(page.Address);
                if (saved == null)
                {
                    string query = args.OpenedPage.Query;
                    var card = SiteLessons.SearchDraft(Start.SearchHost, query.Substring(1, query.IndexOf('=') - 1));
                    if (card.Problem() == null)
                    {
                        Draft = card;
                        return Offer;
                    }
                }
                return Complete;
            }
        }

        // Only a separately authorised selection can act on a tab.
        internal sealed class SelectionSource
        {
            private readonly string profile, tab, origin;
            private readonly IntPtr window;
            private readonly DateTime at;
            private readonly byte[] address;
            internal readonly string Browser;
            private readonly bool search;
            internal bool Search { get { return search; } }

            // An answer about a result needs a previously observed tab.
            // Its original page and time are checked again before selection.
            internal bool ObservedResult(string owner, DateTime now)
            {
                return search && address != null && window != IntPtr.Zero && !string.IsNullOrEmpty(tab) &&
                    !string.IsNullOrEmpty(Browser) && Current(owner, now);
            }

            internal bool Current(string owner, DateTime now)
            {
                return !string.IsNullOrEmpty(profile) && owner == profile && now >= at && now - at <= Hands.PushWindow;
            }
            private readonly int? switchedGeneration;

            // A switch is evidence for the next explicit command. It says
            // nothing about searches, visible results or playback.
            internal SelectionSource(string owner, DateTime time, IntPtr front, View page, string browser)
                : this(owner, time, front, page)
            {
                switchedGeneration = SkillsExamples.Generation;
                Browser = browser;
                address = Fingerprint(page.Address);
            }

            internal bool CurrentSwitch(string owner, DateTime now)
            {
                return switchedGeneration == SkillsExamples.Generation && Security.On(Security.Windows) &&
                    Security.On(Security.Open) && !string.IsNullOrEmpty(profile) &&
                    owner == profile && now >= at && now - at <= Hands.PushWindow;
            }


            // A demonstration changes the URL. Only this one observation
            // may follow it, within the very same tab and secure origin.
            internal string SearchHost { get { return new Uri(origin).Authority; } }

            internal bool SameSwitchTab(IntPtr front, View page)
            {
                Uri addressNow;
                return CurrentSwitch(SkillsPaths.Data, SimTime.UtcNow) && front != IntPtr.Zero &&
                    front == window && page != null && page.Window == window && !string.IsNullOrEmpty(tab) &&
                    page.Tab == tab && Uri.TryCreate(page.Address, UriKind.Absolute, out addressNow) &&
                    addressNow.Scheme == "https" && addressNow.UserInfo.Length == 0 &&
                    addressNow.GetLeftPart(UriPartial.Authority) == origin;
            }

            private static byte[] Fingerprint(string value)
            {
                using (var hash = System.Security.Cryptography.SHA256.Create())
                    return hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(value));
            }

            internal SelectionSource(string owner, DateTime time, Uri launched, string browser,
                IntPtr observed = default(IntPtr), string observedTab = null)
            {
                search = true;
                window = observed;
                tab = observedTab;
                profile = owner;
                at = time;
                Browser = browser;
                if (launched != null) address = Fingerprint(launched.AbsoluteUri);
            }

            internal SelectionSource(string owner, DateTime time, IntPtr front, View page)
            {
                profile = owner;
                at = time;
                window = front;
                if (page == null) return;
                tab = page.Tab;
                origin = new Uri(page.Address).GetLeftPart(UriPartial.Authority);
            }

            internal bool Matches(string owner, DateTime now, IntPtr front, View page)
            {
                if (front == IntPtr.Zero || !Current(owner, now) || page != null && page.Window != front) return false;
                if (switchedGeneration.HasValue)
                    return CurrentSwitch(owner, now) && page != null && window == front && tab == page.Tab &&
                        System.Collections.StructuralComparisons.StructuralEqualityComparer.Equals(address, Fingerprint(page.Address));
                if (Search)
                    return page != null && address != null &&
                        (window == IntPtr.Zero ? tab == null : window == front && tab != null && tab == page.Tab) &&
                        System.Collections.StructuralComparisons.StructuralEqualityComparer.Equals(address, Fingerprint(page.Address));
                return window == front && (tab == null ? page == null :
                    page != null && tab == page.Tab && origin == new Uri(page.Address).GetLeftPart(UriPartial.Authority));
            }
        }

        // This observation belongs only to the live job. The address never
        // becomes a saved lesson, log entry or part of a prompt.
        internal sealed class View
        {
            internal readonly IntPtr Window;
            internal readonly string Tab, Address;

            private View(IntPtr window, string tab, string address)
            {
                Window = window;
                Tab = tab;
                Address = address;
            }

            internal bool SamePage(View other)
            {
                return other != null && Window == other.Window && Tab == other.Tab && Address == other.Address;
            }

            internal static View Read(IntPtr window)
            {
                if (window == IntPtr.Zero || Hands.Foreground() != window) return null;
                View result = null;
                var worker = new System.Threading.Thread(delegate()
                {
                    try
                    {
                        AutomationElement bar = null;
                        result = Observe(window, Hands.Foreground, Computer.ActiveTab,
                            w => ReadAddress(w, out bar), () => BarIdle(bar));
                    }
                    catch (Exception) { result = null; }
                }) { IsBackground = true };
                worker.Start();
                return worker.Join(1500) && Hands.Foreground() == window ? result : null;
            }

            // Address and tab are separate accessibility reads. A page can
            // switch between them without changing the browser's window.
            internal static View Observe(IntPtr window, Func<IntPtr> front, Func<IntPtr, string> tab,
                Func<IntPtr, string> read, Func<bool> stillIdle = null)
            {
                if (window == IntPtr.Zero || front() != window) return null;
                string id = tab(window);
                if (string.IsNullOrEmpty(id) || front() != window) return null;
                string address = read(window);
                if (string.IsNullOrEmpty(address) || front() != window || tab(window) != id || front() != window ||
                    stillIdle != null && (!stillIdle() || front() != window)) return null;
                return new View(window, id, address);
            }
        }

        // A bare host cannot establish the scheme or a www alias. Only the browser's read-only top document
        // can supply details hidden by the toolbar.
        internal static string ObservedAddress(string bar, string document)
        {
            bar = (bar ?? "").Trim();
            bool explicitScheme = Regex.IsMatch(bar, @"^https?://", RegexOptions.IgnoreCase);
            if (string.IsNullOrEmpty(document)) return explicitScheme ? Address(bar) : null;
            if (!Regex.IsMatch(document, @"^https?://", RegexOptions.IgnoreCase)) return null;
            string actual = Address(document);
            if (actual == null || bar.Length == 0) return null;
            if (explicitScheme) return Address(bar) == actual ? actual : null;
            if (Regex.IsMatch(bar, @"^[a-z][a-z0-9+.-]*://", RegexOptions.IgnoreCase)) return null;
            var uri = new Uri(actual);
            string prefix = uri.Scheme + "://";
            if (Address(prefix + bar) == actual) return actual;
            if (uri.Host.StartsWith("www.", StringComparison.Ordinal) && Address(prefix + "www." + bar) == actual)
                return actual;
            return null;
        }

        private static bool BarIdle(AutomationElement bar)
        {
            return bar != null && !bar.Current.IsOffscreen && !bar.Current.HasKeyboardFocus;
        }

        private static string WindowAddress(IntPtr front)
        {
            AutomationElement bar;
            return ReadAddress(front, out bar);
        }

        private static string ReadAddress(IntPtr front, out AutomationElement toolbar)
        {
            toolbar = null;
            try
            {
                var window = AutomationElement.FromHandle(front);
                using (Process process = Process.GetProcessById(window.Current.ProcessId))
                    if (!Browser(process.ProcessName)) return null;
                var items = window.FindAll(TreeScope.Descendants, new AndCondition(
                    new PropertyCondition(AutomationElement.IsOffscreenProperty, false),
                    new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document))));
                if (items.Count > 256) return null;
                AutomationElement bar = null, page = null;
                int best = 0;
                bool ambiguous = false;
                foreach (AutomationElement item in items)
                {
                    bool doc = item.Current.ControlType == ControlType.Document;
                    if (!doc && item.Current.IsPassword) continue;
                    int score = doc ? 0 : AddressScore(item.Current.AutomationId, item.Current.Name, false);
                    if (!doc && (score == 0 || score < best)) continue;
                    bool? outside = Computer.OutsideDocument(item, window, 32);
                    if (outside == false) continue;
                    if (outside != true || item.Current.IsPassword) return null;
                    if (doc)
                    {
                        if (page != null) return null;
                        page = item;
                        continue;
                    }
                    ambiguous = score == best;
                    best = score;
                    bar = item;
                }
                object pattern;
                if (ambiguous || !BarIdle(bar) ||
                    !bar.TryGetCurrentPattern(ValuePattern.Pattern, out pattern)) return null;
                string display = ((ValuePattern)pattern).Current.Value;
                string address = null;
                if (page != null && page.TryGetCurrentPattern(ValuePattern.Pattern, out pattern))
                {
                    var value = ((ValuePattern)pattern).Current;
                    if (!value.IsReadOnly) return null;
                    address = value.Value;
                }
                string observed = ObservedAddress(display, address);
                if (observed == null || !BarIdle(bar)) return null;
                toolbar = bar;
                return observed;
            }
            catch (Exception) { return null; }
        }
#endif
    }
}
