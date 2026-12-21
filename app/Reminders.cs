using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    // An unreadable saved list, or one with unreadable entries, is copied to <name>.unreadable.json before anything
    // overwrites it, and she carries on with what she could read. They hear once; while the copy fails she doesn't save
    // over it.
    internal sealed class SavedList<T>
    {
        private readonly string path, label, kept;
        private string note;
        private bool uncopied;

        internal SavedList(string path, string label)
        {
            this.path = path;
            this.label = label;
            kept = Path.GetFileNameWithoutExtension(path) + ".unreadable.json";
        }

        private static Exception CopyUnreadable(string path, string kept)
        {
#if CROSS
            try { File.Copy(path, Path.Combine(Path.GetDirectoryName(path), kept), true); return null; }
            catch (Exception error) { return error; }
#else
            return Companion.CopyUnreadable(path, kept);
#endif
        }

        internal List<T> Read(Predicate<T> readable, int most = 0)
        {
            if (!File.Exists(path)) return new List<T>();
            List<T> saved = null;
            Exception error = null;
            try
            {
                using (FileStream input = File.OpenRead(path))
                {
                    if (most > 0 && input.Length > most) return new List<T>();
                    saved = (List<T>)new DataContractJsonSerializer(typeof(List<T>)).ReadObject(input);
                }
            }
            catch (Exception reading) { error = reading; }
            if (saved == null) saved = new List<T>();
            int count = saved.Count;
            saved.RemoveAll(item => item == null || !readable(item));
            if (error == null && saved.Count == count) return saved;
            Exception copying = CopyUnreadable(path, kept);
            uncopied = copying != null;
            // Only the kind of error goes in errors.txt: its message can quote the file.
            Brain.Log("startup", -1, Path.GetFileName(path) + (error == null ? " had entries she couldn't read" : " couldn't be read (" + error.GetType().Name + ")")
                + (uncopied ? " or copied (" + copying.GetType().Name + "), so she won't save over it until she can copy it." : ". The old file is kept as " + kept + "."));
            note = (saved.Count == 0 ? "Your saved " + label + " couldn't be read, so I started a new list." : "Some of your saved " + label + " couldn't be read, so I kept the rest.")
                + (uncopied ? " I couldn't keep a copy of the old file yet, so I won't save over it until I can." : " The old file is kept as " + kept +
#if CROSS
                    " in " + Path.GetDirectoryName(path) + ".");
#else
                    " in " + (Packaged.Is ? Path.GetDirectoryName(path) : "%LocalAppData%\\Capri") + ".");
#endif
            return saved;
        }

        internal void Write(List<T> items, string ending)
        {
            if (uncopied)
            {
                if (CopyUnreadable(path, kept) != null) throw new IOException("Couldn't keep a copy of your old " + Path.GetFileName(path) + ", so I didn't save over it. Try again in a moment.");
                uncopied = false;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ending;
            using (FileStream output = File.Create(temporary)) new DataContractJsonSerializer(typeof(List<T>)).WriteObject(output, items);
            if (File.Exists(path)) File.Replace(temporary, path, null); else File.Move(temporary, path);
        }

        // Her reply, with what happened to the file ahead of it the first time.
        internal string Told(string reply)
        {
            string told = Interlocked.Exchange(ref note, null);
            return told == null ? reply : told + "\n" + reply;
        }
    }

    [DataContract]
    internal sealed class Reminder
    {
        [DataMember] public string Text;
        [DataMember] public string When;
        [DataMember] public bool Said;
        // Empty for a one off. "day", "week", a weekday name, or a number of minutes.
        [DataMember] public string Repeat;
        [DataMember(EmitDefaultValue = false)] public string RoutineName;

        internal DateTime Due { get { return DateTime.ParseExact(When, "o", CultureInfo.InvariantCulture, DateTimeStyles.None); } }
    }

    [DataContract]
    internal sealed class Routine
    {
        [DataMember] public string Phrase;
        [DataMember] public string Steps;
    }

    internal sealed class Reminders
    {
        private readonly object gate = new object();
        private readonly SavedList<Reminder> remindersFile;
        private readonly SavedList<Routine> routinesFile;
        private List<Reminder> reminders;
        private List<Routine> routines;
        [ThreadStatic] private static HashSet<string> running;
        internal Func<DateTime> Now = delegate { return DateTime.Now; };

        internal Reminders(string folder, DateTime started)
        {
            remindersFile = new SavedList<Reminder>(Path.Combine(folder, "reminders.json"), "reminders");
            routinesFile = new SavedList<Routine>(Path.Combine(folder, "routines.json"), "routines");
            reminders = remindersFile.Read(delegate(Reminder reminder)
            {
                DateTime due;
                if (string.IsNullOrWhiteSpace(reminder.Text) || !DateTime.TryParseExact(reminder.When, "o", CultureInfo.InvariantCulture, DateTimeStyles.None, out due)) return false;
                return true;
            });
            routines = routinesFile.Read(routine => Key(routine.Phrase).Length > 0 && !string.IsNullOrWhiteSpace(routine.Steps));
        }

        internal string Remind(ToolArguments args) { return remindersFile.Told(RemindReply(args)); }

        // A due errand offers its saved routine for local review. Never interpret reminder text as instructions.
        private readonly Dictionary<string, DateTime> offered = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        internal string Schedule(string when, string phrase)
        {
            lock (gate)
            {
                phrase = phrase.Trim();
                if (when.Length > 80 || phrase.Length > 80 || phrase.StartsWith("/") || Steps(phrase) == null)
                    return "Choose a saved routine";
                var route = Route(phrase);
                if (route.Key != "routine" || route.Value.Action != "run") return "Choose another phrase";
                if (reminders.Exists(r => !r.Said && r.RoutineName != null && Key(r.RoutineName) == Key(phrase)))
                    return "Already scheduled";
                return remindersFile.Told(RemindReply(new ToolArguments { Text = "Errand " + phrase, When = when.Trim() }, phrase));
            }
        }

        internal string Offered(string phrase, DateTime now, bool take)
        {
            lock (gate)
            {
                string key = phrase;
                DateTime until;
                if (!offered.TryGetValue(key, out until)) return null;
                if (take || now >= until) offered.Remove(key);
                return now < until ? Steps(phrase) : null;
            }
        }

        private string RemindReply(ToolArguments args, string routine = null)
        {
            lock (gate)
            {
                if (args.Action == "list")
                {
                    List<Reminder> waiting = reminders.FindAll(pending => !pending.Said);
                    waiting.Sort(delegate(Reminder left, Reminder right) { return left.Due.CompareTo(right.Due); });
                    List<string> lines = waiting.ConvertAll(listed => listed.Due.ToString("f") + ": " + listed.Text + (string.IsNullOrEmpty(listed.Repeat) ? "" : " (every " + listed.Repeat + ")"));
                    return lines.Count == 0 ? "You have no reminders waiting." : "Your reminders:\n" + string.Join("\n", lines.ToArray());
                }
                List<Reminder> changed = new List<Reminder>(reminders);
                if (args.Action == "cancel")
                {
                    string wanted = Key(args.Text);
                    if (wanted.Length == 0 || wanted == "the" || wanted == "my") return "Couldn't find that reminder.";
                    Reminder cancelled = changed.Find(exact => !exact.Said && Key(exact.Text) == wanted)
                        ?? changed.Find(part => !part.Said && (" " + Key(part.Text) + " ").Contains(" " + wanted + " "));
                    if (cancelled == null) return "Couldn't find that reminder.";
                    changed.Remove(cancelled);
                    remindersFile.Write(changed, ".new");
                    reminders = changed;
                    return "Cancelled your reminder: " + cancelled.Text;
                }
                DateTime when;
                if (string.IsNullOrWhiteSpace(args.Text)) return "What should I remind you about?";
                // "every monday at 6" leaves "monday at 6" behind for the time parser, which already reads it.
                string said = args.When;
                string over = Repeating(ref said);
                if (over != null && said.Length == 0)
                {
                    // "every 20 minutes" says when the first one is by itself; a named day or a plain day does not.
                    int each;
                    said = int.TryParse(over, NumberStyles.Integer, CultureInfo.InvariantCulture, out each) ? "in " + each + " minutes"
                        : over == "day" ? "tomorrow 9am" : over == "week" || over == "month" ? "tomorrow 9am" : over;
                }
                if (!Parse(said, Now(), out when)) return "What time should I remind you? Try in 20 minutes, on Friday at 6, or every day at 9.";
                changed.Add(new Reminder { Text = args.Text.Trim(), RoutineName = routine, Repeat = over, When = DateTime.SpecifyKind(when, DateTimeKind.Unspecified).ToString("o", CultureInfo.InvariantCulture) });
                remindersFile.Write(changed, ".new");
                reminders = changed;
                return (over == null ? "I'll remind you " : "I'll remind you every time, starting ") + when.ToString("f") + ": " + args.Text.Trim();
            }
        }

        // Lines due now from elsewhere (her calendar), said before her own reminders and not kept.
        private readonly List<string> dueNow = new List<string>();

        internal void Say(string line)
        {
            lock (gate) dueNow.Add(line);
        }

        internal bool Waiting(DateTime now)
        {
            lock (gate) return dueNow.Count > 0 || reminders.Exists(reminder => !reminder.Said && reminder.Due <= now);
        }

        internal string Take(DateTime now)
        {
            lock (gate)
            {
                if (dueNow.Count > 0) { string first = dueNow[0]; dueNow.RemoveAt(0); return first; }
                Reminder next = null;
                foreach (Reminder candidate in reminders)
                    if (!candidate.Said && candidate.Due <= now && (next == null || candidate.Due < next.Due)) next = candidate;
                if (next == null) return null;
                DateTime was = next.Due;
                if (string.IsNullOrEmpty(next.Repeat)) next.Said = true;
                else next.When = Again(was, next.Repeat, now).ToString("o", CultureInfo.InvariantCulture);
                try { remindersFile.Write(reminders, ".new"); }
                catch { next.Said = false; next.When = was.ToString("o", CultureInfo.InvariantCulture); throw; }
                if (!string.IsNullOrWhiteSpace(next.RoutineName))
                {
                    if (Steps(next.RoutineName) == null) return "Routine unavailable · " + next.RoutineName;
                    foreach (string key in new List<string>(offered.Keys)) if (offered[key] <= now) offered.Remove(key);
                    offered[next.RoutineName] = now.AddMinutes(10);
                    return "Errand · /errand run " + next.RoutineName;
                }
                string line = "Reminder: " + next.Text;
                string overdue = Overdue(next.Due, now);
                return overdue == null ? line : line + (Regex.IsMatch(line, @"[.!?]$") ? " " : ". ") + overdue;
            }
        }

        // Minutes while it's still the same sitting, hours within the day, and the date after that: "1440 minutes ago" helps nobody.
        internal static string Overdue(DateTime due, DateTime now)
        {
            TimeSpan late = now - due;
            if (late.TotalMinutes <= 1) return null;
            if (late.TotalMinutes < 90)
            {
                int minutes = (int)late.TotalMinutes;
                return "That was due " + minutes.ToString(CultureInfo.InvariantCulture) + (minutes == 1 ? " minute" : " minutes") + " ago.";
            }
            if (late.TotalHours < 24) return "That was due about " + ((int)Math.Round(late.TotalHours)).ToString(CultureInfo.InvariantCulture) + " hours ago.";
            return "That was due " + due.ToString("f") + ".";
        }

        internal string Routine(ToolArguments args) { return routinesFile.Told(RoutineReply(args)); }

        private string RoutineReply(ToolArguments args)
        {
            lock (gate)
            {
                if (args.Action == "list")
                {
                    List<string> lines = routines.ConvertAll(listedRoutine => listedRoutine.Phrase + ": " + listedRoutine.Steps);
                    return lines.Count == 0 ? "You have no saved routines." : "Your routines:\n" + string.Join("\n", lines.ToArray());
                }
                string phrase = (args.Phrase ?? "").Trim().Trim('"', '\'', '“', '”');
                if (Key(phrase).Length == 0) return "What phrase should start your routine?";
                List<Routine> changed = new List<Routine>(routines);
                Routine existing = changed.Find(savedRoutine => Key(savedRoutine.Phrase) == Key(phrase));
                if (args.Action == "forget")
                {
                    if (existing == null) return "Couldn't find that routine.";
                    changed.Remove(existing);
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(args.Steps)) return "What should I do when you say " + phrase + "?";
                    if (existing != null) changed.Remove(existing);
                    changed.Add(new Routine { Phrase = phrase, Steps = args.Steps.Trim() });
                }
                routinesFile.Write(changed, ".new");
                routines = changed;
                return args.Action == "forget" ? "Forgot your routine: " + phrase : "When you say " + phrase + ", I'll " + args.Steps.Trim();
            }
        }

        internal string Steps(string phrase)
        {
            lock (gate)
            {
                Routine found = routines.Find(item => Key(item.Phrase) == Key(phrase));
                return found == null ? null : found.Steps;
            }
        }

        internal string Run(string phrase, Func<string, string> run)
        {
            string steps = Steps(phrase);
            if (steps == null) return routinesFile.Told("Couldn't find that routine.");
            if (running == null) running = new HashSet<string>();
            string key = Key(phrase);
            if (!running.Add(key)) return "Already doing that routine.";
            try { return run(steps); }
            finally { running.Remove(key); }
        }

        // How a timer names itself, so "10 mins" and "10 minutes" are both a "10 minute" timer.
        static string TimerSize(string span)
        {
            span = Regex.Replace(span.Trim(), @"^(?:an?|one) ", "1 ", RegexOptions.IgnoreCase);
            span = Regex.Replace(span, @"\b(?:minutes|mins?)\b", "minute", RegexOptions.IgnoreCase);
            span = Regex.Replace(span, @"\b(?:hours|hrs?)\b", "hour", RegexOptions.IgnoreCase);
            return Regex.Replace(span, @"\b(?:seconds|secs?)\b", "second", RegexOptions.IgnoreCase);
        }

        internal KeyValuePair<string, ToolArguments> Route(string said)
        {
            string text = Hands.Asked(said);
            Match list = Regex.Match(text, @"^(?:what (?:reminders|routines) do i have|(?:list|show)(?: me)?(?: my)? (?:reminders|routines)|what are my (?:reminders|routines))$", RegexOptions.IgnoreCase);
            if (list.Success) return Call(Regex.IsMatch(text, @"\broutines\b", RegexOptions.IgnoreCase) ? "routine" : "remind", new ToolArguments { Action = "list" });
            if (Regex.IsMatch(Fold(text), @"^(?:que recordatorios tengo|quels (?:sont mes rappels|rappels ai-je)|welche erinnerungen habe ich|jakie mam przypomnienia|quais (?:sao (?:os )?meus lembretes|lembretes (?:eu )?tenho))$")) return Call("remind", new ToolArguments { Action = "list" });
            Match cancel = Regex.Match(text, @"^(?:cancel|remove|delete|forget)(?: the| my)? (.+?) reminder$", RegexOptions.IgnoreCase);
            if (!cancel.Success) cancel = Regex.Match(text, @"^(?:cancela (?:el )?recordatorio (?:de la |del |de )?|annule (?:le )?rappel (?:de |pour )?|(?:lösche|losche) (?:die )?erinnerung (?:an )?|anuluj przypomnienie (?:o )?|(?:cancele|cancela) (?:o )?lembrete (?:de |da |do )?)(.+)$", RegexOptions.IgnoreCase);
            if (cancel.Success && !Regex.IsMatch(Key(cancel.Groups[1].Value), @"^(?:the|my)$")) return Call("remind", new ToolArguments { Action = "cancel", Text = cancel.Groups[1].Value });
            // "Cancel my timer" or "stop the 10 min timer": a timer is a reminder whose words say timer.
            Match unset = Regex.Match(text, @"^(?:cancel|stop|remove|delete|forget|end|kill)(?: the| my)?((?: \S+)? (?:minutes?|mins?|hours?|hrs?|seconds?|secs?))? timer$", RegexOptions.IgnoreCase);
            if (unset.Success) return Call("remind", new ToolArguments { Action = "cancel", Text = (TimerSize(unset.Groups[1].Value) + " timer").Trim() });
            Match forget = Regex.Match(text, @"^(?:forget|remove|delete)(?: the| my)? (.+?) routine$", RegexOptions.IgnoreCase);
            if (forget.Success && Steps(forget.Groups[1].Value) != null) return Call("routine", new ToolArguments { Action = "forget", Phrase = forget.Groups[1].Value });
            const string actions = @"(?:open|launch|start|run|play|turn|mute|unmute|pause|resume|close|switch|search|google|look|tell|send|write|type|press|click|take|show|set|remind|go|dance|shut|lock|join|leave|make|create|move)\b";
            Match routine = Regex.Match(text, @"^when i say\s+[""“](.+?)[""”][\s,:]+(" + actions + @".*)$", RegexOptions.IgnoreCase);
            if (!routine.Success) routine = Regex.Match(text, @"^when i say\s+(.+?),\s*(" + actions + @".*)$", RegexOptions.IgnoreCase);
            if (routine.Success && Key(routine.Groups[1].Value).Length > 0)
                return Call("routine", new ToolArguments { Phrase = routine.Groups[1].Value, Steps = routine.Groups[2].Value });
            string steps = running != null && running.Contains(Key(said)) ? null : Steps(said);
            if (steps != null) return Call("routine", new ToolArguments { Action = "run", Phrase = said });
            ToolArguments timing = Stopwatches.Request(text);
            if (timing != null) return Call("stopwatch", timing);
            string[] starters =
            {
                @"^remind me\s+(.+)$", @"^recu[eé]rdame\s+(.+)$", @"^rappelle[- ]moi\s+(.+)$",
                @"^erinnere mich\s+(.+)$", @"^przypomnij mi\s+(.+)$", @"^(?:lembra[- ]me|lembre[- ]me|me lembre|me lembra)\s+(.+)$"
            };
            DateTime now = Now();
            // A timer is a reminder that says it's done: "set a timer for 10 minutes", "timer 30 seconds" or "start a 5 minute timer".
            const string Starting = @"^(?:(?:set|start|make|put on|put|give me)\s+(?:me\s+|up\s+)?(?:a\s+|an\s+)?)?";
            Match timer = Regex.Match(text, Starting + @"timer\s+(?:for\s+)?(.+?)$", RegexOptions.IgnoreCase);
            Match sized = Regex.Match(text, Starting + @"(\S+(?:\s+and\s+a\s+half)?)[\s-](minutes?|mins?|hours?|hrs?|seconds?|secs?)\s+timer$", RegexOptions.IgnoreCase);
            string span = timer.Success ? timer.Groups[1].Value.Trim() : sized.Success ? sized.Groups[1].Value + " " + sized.Groups[2].Value : null;
            DateTime timerDue;
            if (span != null && Parse("in " + span, now, out timerDue))
                return Call("remind", new ToolArguments { Text = "your " + TimerSize(span) + " timer is done", When = "in " + span });
            foreach (string starter in starters)
            {
                Match ask = Regex.Match(text, starter, RegexOptions.IgnoreCase);
                if (!ask.Success) continue;
                string rest = ask.Groups[1].Value;
                foreach (Match gap in Regex.Matches(rest, @"\s+", RegexOptions.RightToLeft))
                {
                    DateTime due;
                    string when = rest.Substring(0, gap.Index).TrimEnd(',');
                    if (!Parse(when, now, out due)) continue;
                    string note = rest.Substring(gap.Index).TrimStart(' ', ',');
                    note = Regex.Replace(note, @"^(?:to\s+|que\s+|de\s+|d['’]|daran[, ]+(?:dass\s+)?|dass\s+|(?:żeby|zeby|aby|by)\s+|para\s+)", "", RegexOptions.IgnoreCase).Trim();
                    if (note.Length == 0 || Regex.IsMatch(Fold(note), @"^\p{N}|^(?:at|a las|a la|a|um|o|as|to|de|para|daran|zeby|aby|am|pm|in|on|and|half|after|before|today|tomorrow|tonight|next|this|morning|afternoon|evening|minutes?|hours?|seconds?|days?|weeks?|manana|demain|morgen|jutro|amanha|esta noche|ce soir|heute|dzis|dzisiaj|hoje|esta noite|morgens|abends|rano|wieczorem|du soir)(?:\s|$)")) continue;
                    return Call("remind", new ToolArguments { Text = note, When = when });
                }
                return new KeyValuePair<string, ToolArguments>();
            }
            Match later = Regex.Match(text, @"^(.+?)\s+(?:tell me to|remind me to|dime que|rappelle[- ]moi de|dis[- ]moi de|sag mir[, ]+(?:dass\s+)?|powiedz mi[, ]+(?:(?:żeby|zeby|aby)\s+)?|(?:me diga|diga[- ]me|lembre[- ]me)\s+(?:para|de))\s*(.+)$", RegexOptions.IgnoreCase);
            DateTime laterDue;
            if (later.Success && Parse(later.Groups[1].Value, now, out laterDue) && later.Groups[2].Value.Trim().Length > 0)
                return Call("remind", new ToolArguments { Text = later.Groups[2].Value.Trim(), When = later.Groups[1].Value });
            return new KeyValuePair<string, ToolArguments>();
        }

        private static KeyValuePair<string, ToolArguments> Call(string tool, ToolArguments args) { return new KeyValuePair<string, ToolArguments>(tool, args); }

        internal static string Key(string text)
        {
            string plain = Regex.Replace(Fold(text).Replace("'", ""), @"[^\p{L}\p{N}\s]", " ");
            plain = Regex.Replace(plain, @"\s+", " ").Trim();
            return Regex.Replace(plain, @"^(?:hey\s+)?capri(?:\s+|$)", "");
        }

        private static string Fold(string text)
        {
            StringBuilder plain = new StringBuilder();
            foreach (char letter in (text ?? "").ToLowerInvariant().Replace('’', '\'').Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark) plain.Append(letter == 'ł' ? 'l' : letter);
            return Regex.Replace(plain.ToString().Normalize(NormalizationForm.FormC), @"\s+", " ").Trim();
        }

        private static double Number(string text)
        {
            double value;
            if (double.TryParse(text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value)) return value;
            string[] words =
            {
                "zero|cero|null", "a|an|one|un|una|une|ein|eine|einer|einen|eins|um|uma|jeden|jedna|jednej",
                "two|dos|deux|zwei|dwa|dwie|dois|duas", "three|tres|trois|drei|trzy", "four|cuatro|quatre|vier|cztery|quatro",
                "five|cinco|cinq|funf|piec|piatej", "six|seis|sechs|szesc|szostej", "seven|siete|sept|sieben|siedem|sete|siodmej",
                "eight|ocho|huit|acht|osiem|oito|osmej", "nine|nueve|neuf|neun|dziewiec|nove|dziewiatej",
                "ten|diez|dix|zehn|dziesiec|dez|dziesiatej", "eleven|once|onze|elf|jedenascie", "twelve|doce|douze|zwolf|dwanascie|doze",
                "thirteen|trece|treize|dreizehn|trzynascie|treze", "fourteen|catorce|quatorze|vierzehn|czternascie|catorze",
                "fifteen|quince|quinze|funfzehn|pietnascie", "sixteen|dieciseis|seize|sechzehn|szesnascie|dezesseis|dezasseis",
                "seventeen|diecisiete|dix-sept|siebzehn|siedemnascie|dezessete|dezassete", "eighteen|dieciocho|dix-huit|achtzehn|osiemnascie|dezoito",
                "nineteen|diecinueve|dix-neuf|neunzehn|dziewietnascie|dezenove", "twenty|veinte|vingt|zwanzig|dwadziescia|vinte",
                "twenty one|veintiuno|vingt et un|einundzwanzig|dwadziescia jeden|vinte e um",
                "twenty two|veintidos|vingt-deux|zweiundzwanzig|dwadziescia dwa|vinte e dois",
                "twenty three|veintitres|vingt-trois|dreiundzwanzig|dwadziescia trzy|vinte e tres"
            };
            for (int word = 0; word < words.Length; word++) if (Array.IndexOf(words[word].Split('|'), text) >= 0) return word;
            if (Regex.IsMatch(text, @"^(?:half(?: an?| of an?)?|media|une demi|demi|einer halben|einer halbe|meia|pol)$")) return 0.5;
            if (text == "thirty" || text == "treinta" || text == "trente" || text == "dreissig" || text == "dreißig" || text == "trzydziesci" || text == "trinta") return 30;
            return -1;
        }

        // When a repeating one is next due. Always ahead of now, so a week with her closed does not leave it
        // firing once for every day it missed.
        internal static DateTime Again(DateTime was, string repeat, DateTime now)
        {
            string how = (repeat ?? "").Trim().ToLowerInvariant();
            DateTime next = was;
            int minutes;
            try
            {
                if (how == "day") { do { next = next.AddDays(1); } while (next <= now); }
                else if (how == "week") { do { next = next.AddDays(7); } while (next <= now); }
                else if (how == "month") { do { next = next.AddMonths(1); } while (next <= now); }
                else if (int.TryParse(how, NumberStyles.Integer, CultureInfo.InvariantCulture, out minutes) && minutes > 0)
                { do { next = next.AddMinutes(minutes); } while (next <= now); }
                else
                {
                    int want = Weekday(how);
                    if (want < 0) return now.AddDays(1);
                    do { next = next.AddDays(1); } while (next <= now || (int)next.DayOfWeek != want);
                }
            }
            catch (ArgumentOutOfRangeException) { return now.AddDays(1); }
            return next;
        }

        private static readonly string[] Days = { "sunday", "monday", "tuesday", "wednesday", "thursday", "friday", "saturday" };

        internal static int Weekday(string word)
        {
            string plain = (word ?? "").Trim().ToLowerInvariant();
            for (int at = 0; at < Days.Length; at++)
                if (plain == Days[at] || (plain.Length >= 3 && Days[at].StartsWith(plain, StringComparison.Ordinal))) return at;
            return -1;
        }

        // "every day at 9", "every monday", "every 20 minutes". What comes back is what to put in Repeat, and
        // text is left holding the rest so the time still parses the way it always did.
        internal static string Repeating(ref string text)
        {
            string plain = (text ?? "").Trim();
            Match found = Regex.Match(plain, @"^every\s+(day|week|month|weekday|other day|\d+\s*(?:min(?:ute)?s?|hours?|days?|weeks?)|[a-z]+)\b\s*(.*)$", RegexOptions.IgnoreCase);
            if (!found.Success) return null;
            string how = found.Groups[1].Value.Trim().ToLowerInvariant(), rest = found.Groups[2].Value.Trim();
            string said;
            Match span = Regex.Match(how, @"^(\d+)\s*(min(?:ute)?s?|hours?|days?|weeks?)$", RegexOptions.IgnoreCase);
            if (span.Success)
            {
                int count = int.Parse(span.Groups[1].Value, CultureInfo.InvariantCulture);
                string unit = span.Groups[2].Value.ToLowerInvariant();
                int each = unit.StartsWith("h", StringComparison.Ordinal) ? count * 60
                    : unit.StartsWith("d", StringComparison.Ordinal) ? count * 1440
                    : unit.StartsWith("w", StringComparison.Ordinal) ? count * 10080 : count;
                if (each <= 0) return null;
                said = each.ToString(CultureInfo.InvariantCulture);
            }
            else if (how == "day" || how == "week" || how == "month") said = how;
            else if (Weekday(how) >= 0) said = Days[Weekday(how)];
            else return null;
            text = rest;
            return said;
        }

        internal static bool Parse(string text, DateTime now, out DateTime when)
        {
            when = now;
            string plain = Fold(text).TrimEnd('.', ',', '!', '?');
            if (plain.StartsWith("on ", StringComparison.Ordinal) || Regex.IsMatch(plain, @"^\d{4}-\d{2}-\d{2}(?:\s|$)")) return Calendar(plain, now, out when);
            Match relative = Regex.Match(plain, @"^(?:in|en|dans|za|em|dentro de|daqui a)\s+(.*?)\s*(minutes?|mins?|minutos?|minuten|minut(?:e|y|a)?|hours?|hrs?|horas?|heures?|stunden?|godzin(?:e|y|a)?|seconds?|secs?|segundos?|secondes?|sekunden?|sekund(?:e|y|a)?|days?|weeks?)$");
            if (relative.Success)
            {
                string amount = relative.Groups[1].Value.Trim().TrimEnd('-');
                double count = amount.Length == 0 ? 1 : Number(amount);
                if (count <= 0) return false;
                // Seconds are for timers, like a 30 second one.
                double minutes = Regex.IsMatch(relative.Groups[2].Value, @"^weeks?$") ? count * 10080 : Regex.IsMatch(relative.Groups[2].Value, @"^days?$") ? count * 1440 : Regex.IsMatch(relative.Groups[2].Value, @"^(?:h|stund|godzin)") ? count * 60 : Regex.IsMatch(relative.Groups[2].Value, @"^(?:sec|seg|sek)") ? count / 60 : count;
                try { when = now.AddMinutes(minutes); return when > now; }
                catch (ArgumentOutOfRangeException) { return false; }
            }
            // A day by name, which the calendar branch never covered: it wanted a number in the date.
            Match named = Regex.Match(plain, @"^(?:(next|this|on)\s+)?(sunday|monday|tuesday|wednesday|thursday|friday|saturday)\b\s*(.*)$");
            if (named.Success)
            {
                int want = Weekday(named.Groups[2].Value);
                string after = named.Groups[3].Value.Trim();
                int hour2 = 9, minute2 = 0;
                bool meridiem2;
                if (after.Length > 0)
                {
                    after = Regex.Replace(after, @"^(?:at|a las|a la|um|o|as|pelas)\s+", "");
                    if (after.Length > 0 && !Clock(after, out hour2, out minute2, out meridiem2)) return false;
                }
                DateTime day = now.Date;
                // "next" always means the one after this week's, even when this week's has not happened yet.
                bool later = string.Equals(named.Groups[1].Value, "next", StringComparison.OrdinalIgnoreCase);
                do { day = day.AddDays(1); } while ((int)day.DayOfWeek != want);
                if (later) day = day.AddDays(7);
                when = day.AddHours(hour2).AddMinutes(minute2);
                return when > now;
            }
            bool tomorrow = Regex.IsMatch(plain, @"^(?:tomorrow|manana|demain|morgen|jutro|amanha)(?:\s|$)");
            if (tomorrow) plain = Regex.Replace(plain, @"^\S+\s*", "");
            bool tonight = Regex.IsMatch(plain, @"^(?:tonight|esta noche|ce soir|heute abend|dzis(?:iaj)? wieczorem|hoje a noite|esta noite)(?:\s|$)");
            if (tonight) plain = Regex.Replace(plain, @"^(?:tonight|esta noche|ce soir|heute abend|dzis(?:iaj)? wieczorem|hoje a noite|esta noite)\s*", "");
            bool at = Regex.IsMatch(plain, @"^(?:at|a las|a la|a|um|o|as|pelas)\s+");
            if (at) plain = Regex.Replace(plain, @"^(?:at|a las|a la|a|um|o|as|pelas)\s+", "");
            if (plain.Length == 0 && !tomorrow && !tonight) return false;
            int hour, minute;
            bool meridiem = false;
            if (plain.Length == 0) { hour = tonight ? 20 : 9; minute = 0; }
            else if (!Clock(plain, out hour, out minute, out meridiem)) return false;
            if (!at && !tomorrow && !tonight && !Regex.IsMatch(plain, @"\d\s*(?:[:h]|[ap]\.?m|uhr|heures?)|^(?:half past|midnight|noon)\b")) return false;
            if (tonight && hour > 0 && hour < 12 && !Regex.IsMatch(plain, @"\bam$")) hour += 12;
            try
            {
                when = now.Date.AddDays(tomorrow ? 1 : 0).AddHours(hour).AddMinutes(minute);
                if (!tomorrow && !tonight && !meridiem && hour > 0 && hour < 12 && when <= now && when.AddHours(12) > now) when = when.AddHours(12);
                if (!tomorrow && when <= now) when = when.AddDays(1);
                return true;
            }
            catch (ArgumentOutOfRangeException) { return false; }
        }

        private static bool Calendar(string text, DateTime now, out DateTime when)
        {
            when = now;
            Match date = Regex.Match(text, @"^(?:on )?(\d{4}-\d{2}-\d{2}|\d{1,2}(?:st|nd|rd|th)? [a-z]+(?: \d{4})?|[a-z]+ \d{1,2}(?:st|nd|rd|th)?(?:,? \d{4})?)(?: (?:at )?(.+))?$");
            if (!date.Success) return false;
            string day = Regex.Replace(date.Groups[1].Value.Replace(",", ""), @"(?<=\d)(?:st|nd|rd|th)\b", "");
            int hour = 9, minute = 0;
            bool meridiem;
            if (date.Groups[2].Success && !Clock(date.Groups[2].Value, out hour, out minute, out meridiem)) return false;
            bool year = Regex.IsMatch(day, @"\b\d{4}\b");
            string[] formats = { "yyyy-MM-dd", "d MMMM yyyy", "d MMM yyyy", "MMMM d yyyy", "MMM d yyyy" };
            for (int next = 0; next <= (year ? 0 : 8) && now.Year + next <= 9999; next++)
            {
                DateTime picked;
                if (!DateTime.TryParseExact(year ? day : day + " " + (now.Year + next).ToString(CultureInfo.InvariantCulture), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out picked)) continue;
                when = picked.AddHours(hour).AddMinutes(minute);
                if (when > now) return true;
            }
            when = now;
            return false;
        }

        private static bool Clock(string text, out int hour, out int minute, out bool meridiem)
        {
            hour = 0;
            minute = 0;
            meridiem = false;
            string plain = text.Replace("a.m.", "am").Replace("p.m.", "pm").Replace("a.m", "am").Replace("p.m", "pm");
            plain = Regex.Replace(plain, @"\s+(?:de la tarde|de la noche|du soir|de l'apres-midi|nachmittags|abends|po poludniu|wieczorem|da tarde|da noite)$", " pm");
            plain = Regex.Replace(plain, @"\s+(?:de la manana|du matin|morgens|rano|da manha)$", " am");
            if (Regex.IsMatch(plain, @"^(?:midnight|medianoche|minuit|mitternacht|polnoc|polnocy|meia-noite)$")) return true;
            if (Regex.IsMatch(plain, @"^(?:noon|midday|mediodia|midi|mittag|poludnie|meio-dia)$")) { hour = 12; return true; }
            bool nextHour = Regex.IsMatch(plain, @"^(?:halb|w pol do)\s+");
            bool half = nextHour || plain.StartsWith("half past ", StringComparison.Ordinal) || Regex.IsMatch(plain, @"\s+(?:y media|et demie|e meia)(?:\s+[ap]m)?$");
            if (half)
            {
                plain = Regex.Replace(plain, @"^(?:half past|halb|w pol do)\s+|\s+(?:y media|et demie|e meia)(?=\s+[ap]m|$)", "");
                minute = 30;
            }
            Match clock = Regex.Match(plain, @"^(.+?)(?:\s*[:h]\s*(\d{1,2}))?\s*(?:h|uhr|heures?)?\s*([ap]m)?$");
            if (!clock.Success) return false;
            string digits = clock.Groups[1].Value.Trim();
            if (digits == "a" || digits == "an") return false;
            double number = Number(digits);
            if (number < 0 || number > 23 || number != Math.Floor(number)) return false;
            hour = (int)number;
            if (clock.Groups[2].Success)
            {
                if (half) return false;
                minute = int.Parse(clock.Groups[2].Value, CultureInfo.InvariantCulture);
            }
            if (minute > 59) return false;
            if (clock.Groups[3].Success)
            {
                meridiem = true;
                if (hour < 1 || hour > 12) return false;
                hour = hour % 12 + (clock.Groups[3].Value == "pm" ? 12 : 0);
            }
            if (nextHour) hour = (hour + 23) % 24;
            return true;
        }
    }

    // Her one stopwatch, with no laps. It counts on a clock that doesn't jump when the PC's time changes, and it isn't
    // saved, so it ends when she closes. Mac and Linux share it.
    internal static class Stopwatches
    {
        private static readonly object gate = new object();
        private static readonly System.Diagnostics.Stopwatch ticking = System.Diagnostics.Stopwatch.StartNew();
        internal static Func<TimeSpan> Clock = delegate { return ticking.Elapsed; };
        private static TimeSpan? started;

        internal static bool Running { get { lock (gate) return started != null; } }

        // Starting it again while it runs only says how long it's been, so asking twice never loses the time.
        internal static string Do(ToolArguments args)
        {
            lock (gate)
            {
                TimeSpan now = Clock();
                if (string.IsNullOrEmpty(args.Action) || args.Action == "start")
                {
                    if (started != null) return "Your stopwatch is already running: " + Words(now - started.Value) + ".";
                    started = now;
                    return "Started your stopwatch.";
                }
                if (started == null) return "Your stopwatch isn't running.";
                string time = Words(now - started.Value);
                if (args.Action != "stop") return "Your stopwatch is at " + time + ".";
                started = null;
                return "Stopped your stopwatch at " + time + ".";
            }
        }

        // Whole seconds, the way a stopwatch shows them, with no part that's 0: "4 minutes 12 seconds", "2 hours", "0 seconds".
        internal static string Words(TimeSpan span)
        {
            long seconds = Math.Max(0, span.Ticks / TimeSpan.TicksPerSecond);
            List<string> parts = new List<string>();
            if (seconds >= 3600) parts.Add(Count(seconds / 3600, "hour"));
            if (seconds / 60 % 60 > 0) parts.Add(Count(seconds / 60 % 60, "minute"));
            if (seconds % 60 > 0 || parts.Count == 0) parts.Add(Count(seconds % 60, "second"));
            return string.Join(" ", parts.ToArray());
        }

        private static string Count(long count, string unit) { return count.ToString(CultureInfo.InvariantCulture) + " " + unit + (count == 1 ? "" : "s"); }

        // Her set phrases, from text Hands.Asked has cleaned up. A bare "how long has it been" only means the stopwatch while it
        // runs; otherwise it's a question for her brain.
        internal static ToolArguments Request(string text)
        {
            string asked = text ?? "";
            if (Regex.IsMatch(asked, @"^(?:(?:start|begin|set|run)(?: up)? (?:(?:a|the|my) )?stopwatch|(?:put|turn) (?:a|the|my) stopwatch on|(?:put|turn) on (?:a|the|my) stopwatch|stopwatch(?: (?:start|on))?)$", RegexOptions.IgnoreCase)) return new ToolArguments { Action = "start" };
            if (Regex.IsMatch(asked, @"^(?:check (?:(?:the|my) )?stopwatch|how long has (?:the|my) stopwatch been (?:running|going|on)|what(?:'?s| is| does) (?:the|my) stopwatch (?:at|on|say|show)|is (?:the|my) stopwatch (?:still )?(?:running|going|on))$", RegexOptions.IgnoreCase)) return new ToolArguments { Action = "check" };
            if (Regex.IsMatch(asked, @"^(?:(?:stop|end|kill|cancel) (?:(?:the|my) )?stopwatch|turn (?:off (?:the|my) stopwatch|(?:the|my) stopwatch off)|stopwatch (?:stop|off))$", RegexOptions.IgnoreCase)) return new ToolArguments { Action = "stop" };
            if (Running && Regex.IsMatch(asked, @"^how long(?: has|'s) it been(?: (?:running|going|so far))?$", RegexOptions.IgnoreCase)) return new ToolArguments { Action = "check" };
            return null;
        }
    }
}
